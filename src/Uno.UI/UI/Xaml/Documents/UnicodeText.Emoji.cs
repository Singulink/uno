#nullable enable

using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml.Documents.TextFormatting;
using Uno.UI.Composition.Drawing;

namespace Microsoft.UI.Xaml.Documents;

internal readonly partial struct UnicodeText
{
	private const int VariationSelector15 = 0xFE0E; // text presentation
	private const int VariationSelector16 = 0xFE0F; // emoji presentation
	private const int CombiningEnclosingKeycap = 0x20E3;

	// Any emoji-presentation codepoint resolves the emoji font: asking for the sequence's base instead would get a text
	// font for the bases that default to text (U+2764 HEAVY BLACK HEART), which U+FE0F asks to draw as emoji. A sequence's
	// own emoji-presentation codepoint is asked for first, so that a packaged subset is judged by what the text draws; this
	// one only for a sequence without one.
	private const int EmojiFontProbe = 0x1F600;

	// Only an emoji base starts an emoji sequence: an emoji codepoint, or a keycap base (# * 0-9) that U+FE0F or U+20E3
	// follows. Every emoji codepoint is at or above U+00A9, so ASCII text costs one comparison per character.
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static bool StartsEmojiSequence(string text, int index, int codepoint, int codepointLength)
		=> codepoint >= 0xA9
			? NotoFontFallbackService.IsEmojiCodepoint(codepoint)
			: codepoint is '#' or '*' or (>= '0' and <= '9')
				&& index + codepointLength < text.Length
				&& text[index + codepointLength] is (char)VariationSelector16 or (char)CombiningEnclosingKeycap;

	private static bool IsTextDefaultEmojiInEmojiFont(int codepoint, FontDetails font)
		=> NotoFontFallbackService.IsEmojiCodepoint(codepoint)
			&& string.Equals(font.FontHandle.FamilyName, EmojiFallbackData.FontFamily, global::System.StringComparison.Ordinal);

	// Variation selectors only choose a presentation: an emoji font needn't map them (Noto Color Emoji doesn't). It maps the
	// rest of a sequence, U+200D and the tag characters included.
	private static bool HasEveryCodepoint(IFont font, string text, int index, int length)
	{
		for (int i = index, codepointLength; i < index + length; i += codepointLength)
		{
			var current = ReadCodepoint(text, i, out codepointLength);
			if (current is not (>= 0xFE00 and <= 0xFE0F) && !font.ContainsGlyph(current))
			{
				return false;
			}
		}

		return true;
	}

	// The first listed family that has the cluster as the text's own font would: a lone codepoint (or the base, for U+FE0E)
	// takes the per-codepoint path to it (false), a colour font with every codepoint draws the sequence (true). Null when none
	// does, or a family before it is still loading: the emoji font draws it until then (fontPending).
	private static bool? ClaimListedEmoji(Inline inline, string[] families, string text, int index, int length, int codepoint, bool perCodepoint, bool asksForText, IFontCacheUpdateListener fontListener, out FontDetails? font, out bool fontPending)
	{
		font = null;
		bool? claim = null;
		(string family, global::System.Threading.Tasks.Task font)? pending = null;
		foreach (var family in families)
		{
			var listed = FontDetailsCache.GetLoadedListedFont(family, inline.FontInfo.FontSize, inline.FontWeight, inline.FontStretch, inline.FontStyle, ref pending, out var holdsBack);
			if (holdsBack)
			{
				break;
			}

			if (listed is null)
			{
				continue;
			}

			if (perCodepoint && listed.FontHandle.ContainsGlyph(codepoint))
			{
				claim = false;
				break;
			}

			if (!asksForText && listed.FontHandle.HasColorGlyphs && HasEveryCodepoint(listed.FontHandle, text, index, length))
			{
				font = listed;
				claim = true;
				break;
			}
		}

		fontPending = pending is not null;
		if (pending is var (pendingFamily, loading))
		{
			ListenForFamily(pendingFamily, loading, fontListener);
		}

		return claim;
	}

	/// <summary>The number of clusters <see cref="GetEmojiClusterLength"/> has scanned, for tests.</summary>
	internal static int EmojiClusterScansForTests { get; private set; }

	/// <summary>
	/// The length of the extended grapheme cluster at <paramref name="index"/> when it is an emoji sequence the browser's
	/// fallback draws whole, with the font for it in <paramref name="clusterFont"/> (null until that font has loaded), or 0
	/// when the cluster takes the per-codepoint path, as it also does when the font it needs can't load. A cluster is drawn
	/// as a colour emoji when one of its codepoints defaults to emoji presentation (Emoji_Presentation=Yes) or U+FE0F asks for
	/// it, and with a text font that has its base when U+FE0E asks for text. A lone emoji-presentation codepoint the text's
	/// own font has stays in it, as with DirectWrite, and so does a whole sequence that the text's own font draws in colour.
	/// <paramref name="fontPending"/> tells whether that font is still loading.
	/// </summary>
	private static int GetEmojiClusterLength(Inline inline, string text, int index, int codepoint, IFontCacheUpdateListener fontListener, out FontDetails? clusterFont, out bool fontPending)
	{
		EmojiClusterScansForTests++;
		clusterFont = null;
		fontPending = false;
		var hasEmoji = false;
		var defaultsToEmoji = false;
		var asksForEmoji = false;
		var asksForText = false;
		var emojiFontKey = EmojiFontProbe;
		var codepoints = 0;
		var length = StringInfo.GetNextTextElementLength(text, index);
		for (int i = index, codepointLength; i < index + length; i += codepointLength)
		{
			var current = ReadCodepoint(text, i, out codepointLength);
			codepoints++;
			asksForEmoji |= current == VariationSelector16;
			asksForText |= current == VariationSelector15;
			if (NotoFontFallbackService.IsEmojiCodepoint(current))
			{
				hasEmoji = true;
				if (!defaultsToEmoji && NotoFontFallbackService.IsDefaultEmojiPresentation(current))
				{
					defaultsToEmoji = true;
					emojiFontKey = current;
				}
			}
		}

		var ownFont = inline.FontInfo.FontHandle;
		if (!hasEmoji || ownFont.ContainsGlyph(codepoint) && (codepoints == 1 || asksForText))
		{
			return 0;
		}

		// The app's own emoji font (a colour font that has every codepoint of the sequence) draws it whole: nothing is fetched.
		// A monochrome font that has the base, such as a text font with U+2764, still takes the emoji font for U+FE0F.
		if (!asksForText && ownFont.HasColorGlyphs && HasEveryCodepoint(ownFont, text, index, length))
		{
			return length;
		}

		// The later families of a FontFamily list are the app's own fonts too, in order.
		if (inline.ListedFamilies is { } families)
		{
			var listedClaim = ClaimListedEmoji(inline, families, text, index, length, codepoint, codepoints == 1 || asksForText, asksForText, fontListener, out var listedFont, out fontPending);
			if (listedClaim is { } wholeInListed)
			{
				clusterFont = listedFont;
				return wholeInListed ? length : 0;
			}
		}

		var fontSize = (float)inline.FontSize;
		if (asksForText)
		{
			// A text font that has the base, or else the per-codepoint path, which takes the emoji font rather than none.
			var textFont = FontDetailsCache.GetTextPresentationFontForCodepoint(codepoint, fontSize, inline.FontWeight, inline.FontStretch, inline.FontStyle);
			clusterFont = TryGetLoadedFont(textFont, ~codepoint, fontListener, out var textFontPending);
			fontPending |= textFontPending;
			return clusterFont is not null || textFontPending ? length : 0;
		}

		if (!(asksForEmoji || defaultsToEmoji))
		{
			return 0;
		}

		// Without the emoji font (it failed to load), a text font that has the sequence's first emoji-presentation codepoint takes
		// the whole sequence, or else the per-codepoint path draws what text fonts have.
		var emojiFont = FontDetailsCache.GetFontForCodepoint(emojiFontKey, fontSize, inline.FontWeight, inline.FontStretch, inline.FontStyle);
		clusterFont = TryGetLoadedFont(emojiFont, emojiFontKey, fontListener, out var emojiFontPending);
		if (clusterFont is not null && FontFallback.IsEmojiFontPackagedCopy && FindMissingEmojiCodepoint(clusterFont.FontHandle, text, index, length) is { } missing)
		{
			// An app's packaged emoji font may be a subset: an emoji codepoint of the sequence it lacks (a skin tone, a regional
			// indicator, a text-default base such as U+2764) replaces it with the download. Until it arrives the sequence stays in
			// the text's font, as for any pending emoji font; if it can't be had, the per-codepoint path draws what the copy has,
			// and the text is laid out again when downloads resume.
			var pausedLookups = FallbackReachability.PausedLookups;
			var replacement = FontDetailsCache.GetEmojiFontForCodepoint(missing, fontSize, inline.FontWeight, inline.FontStretch, inline.FontStyle);
			clusterFont = TryGetLoadedFont(replacement, EmojiReplacementListenerKey + missing, fontListener, out emojiFontPending);
			if (clusterFont is null && !emojiFontPending && FallbackReachability.PausedLookups != pausedLookups)
			{
				ListenForFallbackDownloads(fontListener);
			}
		}

		fontPending |= emojiFontPending;
		return clusterFont is not null || emojiFontPending ? length : 0;
	}

	// Listener keys for an emoji font replacement, apart from the codepoints' own (and from ~codepoint for text presentation).
	private const int EmojiReplacementListenerKey = 0x110000;

	// The first codepoint of the sequence the font lacks, among those the pinned emoji font maps, so that a complete copy is
	// never replaced: an emoji codepoint, a keycap base or a tag character a subdivision flag uses (0-9, a-z, the cancel tag).
	// Joiners and variation selectors aren't looked up.
	private static int? FindMissingEmojiCodepoint(IFont font, string text, int index, int length)
	{
		for (int i = index, codepointLength; i < index + length; i += codepointLength)
		{
			var current = ReadCodepoint(text, i, out codepointLength);
			if ((NotoFontFallbackService.IsEmojiCodepoint(current) || current is '#' or '*' or (>= '0' and <= '9') or (>= 0xE0030 and <= 0xE0039) or (>= 0xE0061 and <= 0xE007A) or 0xE007F)
				&& !font.ContainsGlyph(current))
			{
				return current;
			}
		}

		return null;
	}
}
