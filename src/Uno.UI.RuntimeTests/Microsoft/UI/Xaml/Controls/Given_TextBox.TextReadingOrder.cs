using System;
using System.Threading.Tasks;
using Windows.Foundation;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Uno.UI.RuntimeTests.Helpers;
using static Private.Infrastructure.TestServices;
using static Uno.UI.RuntimeTests.Helpers.TextInkHelper;

namespace Uno.UI.RuntimeTests.Tests.Windows_UI_Xaml_Controls;

// TextBox.TextReadingOrder and PasswordBox.TextReadingOrder, read from the ink of text that ends in dots. Measured on
// WinUI: with DetectFromContent (the default) the text reads in the direction of its first strong character, otherwise
// in the control's FlowDirection, on every line.
public partial class Given_TextBox
{
	private const string HebrewWithDots = "שלום עולם......";
	private const string LatinWithDots = "Hello world......";

	[TestMethod]
	public void When_TextReadingOrder_Default()
	{
		// CTextBoxBase starts it at DetectFromContent, for both controls.
		Assert.AreEqual(TextReadingOrder.DetectFromContent, new TextBox().TextReadingOrder);
		Assert.AreEqual(TextReadingOrder.DetectFromContent, new PasswordBox().TextReadingOrder);
	}

	[TestMethod]
	[DataRow(typeof(TextBox))]
	[DataRow(typeof(PasswordBox))]
	public void When_TextReadingOrder_Getter_Is_Not_Virtual(System.Type type)
	{
		// Not virtual, as in WinUI: the internal ITextBoxHost the property also implements must not change that.
		var getter = type.GetProperty(nameof(TextBox.TextReadingOrder))?.GetMethod;
		Assert.IsNotNull(getter);
		Assert.IsFalse(getter!.IsVirtual);
	}

	private static TextBox ReadingOrderBox(FlowDirection flowDirection, TextReadingOrder readingOrder, string text, bool acceptsReturn = false) => new()
	{
		Width = 300,
		FontSize = 20,
		FlowDirection = flowDirection,
		TextReadingOrder = readingOrder,
		AcceptsReturn = acceptsReturn,
		Text = text,
		Foreground = new SolidColorBrush(Colors.Red),
		BorderThickness = new Thickness(0),
	};

	private static bool DotsRightOfLetters(RawBitmap bitmap, int top = 0, int bottom = int.MaxValue)
	{
		var ink = Letters(bitmap, Colors.Red, top, bottom);
		Assert.IsFalse(ink.Ink.IsEmpty, "The text should be drawn.");
		return TextInkHelper.DotsOnTheRight(ink);
	}

	// Each row changes the value once the box is drawn: the dots move to the other side of the letters.
	[TestMethod]
	[DataRow(FlowDirection.RightToLeft, LatinWithDots, TextReadingOrder.DetectFromContent, TextReadingOrder.UseFlowDirection, false)]
	[DataRow(FlowDirection.RightToLeft, LatinWithDots, TextReadingOrder.UseFlowDirection, TextReadingOrder.DetectFromContent, true)]
	[DataRow(FlowDirection.LeftToRight, HebrewWithDots, TextReadingOrder.DetectFromContent, TextReadingOrder.UseFlowDirection, true)]
	[DataRow(FlowDirection.LeftToRight, HebrewWithDots, TextReadingOrder.UseFlowDirection, TextReadingOrder.DetectFromContent, false)]
	public async Task When_TextReadingOrder_Changed(FlowDirection flowDirection, string text, TextReadingOrder from, TextReadingOrder to, bool dotsOnTheRight)
	{
		var sut = ReadingOrderBox(flowDirection, from, text);

		try
		{
			var (host, before) = await Show(sut);
			Assert.AreEqual(!dotsOnTheRight, DotsRightOfLetters(before), $"Before the change, with {from}");

			sut.TextReadingOrder = to;

			Assert.AreEqual(dotsOnTheRight, DotsRightOfLetters(await Capture(host)), $"After the change to {to}");
		}
		finally
		{
			WindowHelper.WindowContent = null;
		}
	}

	[TestMethod]
	[DataRow(TextReadingOrder.DetectFromContent, TextReadingOrder.UseFlowDirection, false)]
	[DataRow(TextReadingOrder.UseFlowDirection, TextReadingOrder.DetectFromContent, true)]
	public async Task When_TextReadingOrder_Changed_AcceptsReturn(TextReadingOrder from, TextReadingOrder to, bool dotsOnTheRight)
	{
		// Every paragraph takes the reading order, the second as the first.
		var sut = ReadingOrderBox(FlowDirection.RightToLeft, from, LatinWithDots + "\r" + LatinWithDots, acceptsReturn: true);

		try
		{
			var (host, _) = await Show(sut);
			sut.TextReadingOrder = to;
			var bitmap = await Capture(host);

			var (top, bottom) = InkY(bitmap, Colors.Red);
			var gap = top;
			while (gap < bottom && !InkX(bitmap, Colors.Red, gap, gap).IsEmpty)
			{
				gap++;
			}
			Assert.IsTrue(gap < bottom, $"The text should be drawn on two lines: rows {top}..{bottom}.");
			Assert.AreEqual(dotsOnTheRight, DotsRightOfLetters(bitmap, top, gap), "First line");
			Assert.AreEqual(dotsOnTheRight, DotsRightOfLetters(bitmap, gap, bottom), "Second line");
		}
		finally
		{
			WindowHelper.WindowContent = null;
		}
	}

	[TestMethod]
	[DataRow(TextReadingOrder.DetectFromContent, TextReadingOrder.UseFlowDirection, false)]
	[DataRow(TextReadingOrder.UseFlowDirection, TextReadingOrder.DetectFromContent, true)]
	public async Task When_TextReadingOrder_Changed_Revealed_Password(TextReadingOrder from, TextReadingOrder to, bool dotsOnTheRight)
	{
		var sut = new PasswordBox
		{
			Width = 300,
			FontSize = 20,
			FlowDirection = FlowDirection.RightToLeft,
			PasswordRevealMode = PasswordRevealMode.Visible,
			TextReadingOrder = from,
			Password = LatinWithDots,
			Foreground = new SolidColorBrush(Colors.Red),
			BorderThickness = new Thickness(0),
		};

		try
		{
			var (host, before) = await Show(sut);
			Assert.AreEqual(!dotsOnTheRight, DotsRightOfLetters(before), $"Before the change, with {from}");

			sut.TextReadingOrder = to;

			Assert.AreEqual(dotsOnTheRight, DotsRightOfLetters(await Capture(host)), $"After the change to {to}");
		}
		finally
		{
			WindowHelper.WindowContent = null;
		}
	}

	[TestMethod]
	public async Task When_TextReadingOrder_NumberBox_Default()
	{
		// NumberBox.TextReadingOrder defaults to Default (UseFlowDirection) and its template binds it to its TextBox, as on
		// WinUI. With the TextBox aligned from its content, a number (no strong character) in a right-to-left box aligns
		// from the box's direction: on the right. NumberBox.TextAlignment isn't public on WinUI, so it is set on the TextBox.
		var sut = new NumberBox
		{
			Width = 300,
			FontSize = 20,
			FlowDirection = FlowDirection.RightToLeft,
			Value = 123,
			Foreground = new SolidColorBrush(Colors.Red),
			BorderThickness = new Thickness(0),
		};

		try
		{
			var (host, _) = await Show(sut);
			var inputBox = FindTextBox(sut);
			Assert.IsNotNull(inputBox, "The NumberBox should hold a TextBox.");
			inputBox.TextAlignment = TextAlignment.DetectFromContent;
			var bitmap = await Capture(host);
			var ink = InkX(bitmap, Colors.Red);
			var middle = 150d * bitmap.Width / 340;

			Assert.AreEqual(TextReadingOrder.UseFlowDirection, sut.TextReadingOrder);
			Assert.AreEqual(TextReadingOrder.UseFlowDirection, inputBox.TextReadingOrder);
			Assert.IsTrue(!ink.IsEmpty && ink.Min > middle, $"The number should be drawn on the right half of the box: ink {ink}.");
		}
		finally
		{
			WindowHelper.WindowContent = null;
		}
	}

	private static TextBox FindTextBox(DependencyObject parent)
	{
		for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
		{
			var child = VisualTreeHelper.GetChild(parent, i);
			var found = child as TextBox ?? FindTextBox(child);
			if (found is not null)
			{
				return found;
			}
		}
		return null;
	}

	[TestMethod]
	[DataRow(TextReadingOrder.DetectFromContent, true)]
	[DataRow(TextReadingOrder.UseFlowDirection, false)]
	public async Task When_TextReadingOrder_Selection(TextReadingOrder readingOrder, bool selectionOnTheRight)
	{
		// The dots are selected: their highlight sits where they are drawn.
		var sut = ReadingOrderBox(FlowDirection.RightToLeft, TextReadingOrder.DetectFromContent, LatinWithDots);
		sut.SelectionHighlightColor = new SolidColorBrush(Colors.Lime);
		// Read-only: no delete button appears with focus to move the text.
		sut.IsReadOnly = true;

		try
		{
			var (host, _) = await Show(sut);
			sut.TextReadingOrder = readingOrder;
			// The letters are read before the box takes focus, which changes its foreground on WinUI.
			var letters = Letters(await Capture(host), Colors.Red).Letters;
			Assert.IsFalse(letters.IsEmpty, "The text should be drawn.");
			sut.Focus(FocusState.Programmatic);
			sut.Select("Hello world".Length, "......".Length);
			var selection = InkX(await Capture(host), Colors.Lime);
			Assert.IsFalse(selection.IsEmpty, "The selection should be drawn.");
			Assert.IsTrue(selection.Min > letters.Max || selection.Max < letters.Min, $"The selection ({selection}) should be beside the letters ({letters}).");
			Assert.AreEqual(selectionOnTheRight, selection.Min > letters.Max, $"Whether the selection ({selection}) is right of the letters ({letters}).");
		}
		finally
		{
			WindowHelper.WindowContent = null;
		}
	}

	// Text without a strong character aligns, under TextAlignment.DetectFromContent, to the direction the box keeps: the
	// last strong character's, or the FlowDirection's once a reading order other than DetectFromContent is set (as RichEdit's
	// paragraph direction, which CTextBoxView sets from the FlowDirection then). Measured on WinUI with the text set in code.
	private const string Hebrew = "\u05E9\u05DC\u05D5\u05DD";

	private static TextBox ContentAlignedBox(FlowDirection flowDirection, TextReadingOrder readingOrder, string text)
	{
		var box = ReadingOrderBox(flowDirection, readingOrder, text);
		box.TextAlignment = TextAlignment.DetectFromContent;
		box.IsSpellCheckEnabled = false;
		// The text stays red while the box has focus or the pointer.
		box.Resources["TextControlForegroundFocused"] = new SolidColorBrush(Colors.Red);
		box.Resources["TextControlForegroundPointerOver"] = new SolidColorBrush(Colors.Red);
		return box;
	}

	// The half of the box the text is drawn in: a focused box's delete button narrows the text's room.
	private static async Task<string> ContentInkSide(Grid host, FrameworkElement box)
	{
		var bitmap = await Capture(host);
		var ink = InkX(bitmap, Colors.Red);
		Assert.IsFalse(ink.IsEmpty, "The text should be drawn.");
		var bounds = box.TransformToVisual(host).TransformBounds(new Rect(0, 0, box.ActualWidth, box.ActualHeight));
		var middle = (bounds.Left + bounds.Right) / 2 * bitmap.Width / host.ActualWidth;
		return (ink.Min + ink.Max) / 2d < middle ? "left" : "right";
	}

	[TestMethod]
	[DataRow(FlowDirection.RightToLeft, "123", TextReadingOrder.UseFlowDirection, "right")]
	[DataRow(FlowDirection.RightToLeft, "123", TextReadingOrder.DetectFromContent, "left")]
	[DataRow(FlowDirection.LeftToRight, "123", TextReadingOrder.UseFlowDirection, "left")]
	[DataRow(FlowDirection.RightToLeft, "abc", TextReadingOrder.UseFlowDirection, "left")]
	[DataRow(FlowDirection.LeftToRight, Hebrew, TextReadingOrder.UseFlowDirection, "right")]
	public async Task When_TextReadingOrder_Content_Alignment(FlowDirection flowDirection, string text, TextReadingOrder readingOrder, string side)
	{
		// A strong character decides under either order; without one, a box that reads in its FlowDirection aligns to it.
		var sut = ContentAlignedBox(flowDirection, readingOrder, text);

		try
		{
			var (host, _) = await Show(sut);
			Assert.AreEqual(side, await ContentInkSide(host, sut));
		}
		finally
		{
			WindowHelper.WindowContent = null;
		}
	}

	[TestMethod]
	[DataRow(FlowDirection.RightToLeft, "left,right,right")]
	[DataRow(FlowDirection.LeftToRight, "left,left,left")]
	public async Task When_TextReadingOrder_Changed_Content_Alignment(FlowDirection flowDirection, string sides)
	{
		// "123" from DetectFromContent to UseFlowDirection and back: the change to UseFlowDirection sets the kept direction
		// to the FlowDirection's, and the change back keeps it.
		var sut = ContentAlignedBox(flowDirection, TextReadingOrder.DetectFromContent, "123");

		try
		{
			var (host, _) = await Show(sut);
			var measured = await ContentInkSide(host, sut);
			sut.TextReadingOrder = TextReadingOrder.UseFlowDirection;
			measured += "," + await ContentInkSide(host, sut);
			sut.TextReadingOrder = TextReadingOrder.DetectFromContent;
			measured += "," + await ContentInkSide(host, sut);
			Assert.AreEqual(sides, measured);
		}
		finally
		{
			WindowHelper.WindowContent = null;
		}
	}

	[TestMethod]
	public async Task When_TextReadingOrder_Kept_Direction()
	{
		// A left-to-right box that reads in its FlowDirection, focused while empty: Hebrew, then "123", which keeps the
		// Hebrew's direction (on the right) under either order, until UseFlowDirection is set again.
#if HAS_UNO
		using var _ = TextBoxCore.SetKeyboardRightToLeftForTesting(false);
#endif
		var sut = ContentAlignedBox(FlowDirection.LeftToRight, TextReadingOrder.UseFlowDirection, "");

		try
		{
			var (host, _) = await Show(sut);
			sut.Focus(FocusState.Programmatic);
			await WindowHelper.WaitForIdle();
			sut.Text = Hebrew;
			Assert.AreEqual("right", await ContentInkSide(host, sut), "Hebrew");
			sut.Text = "123";
			Assert.AreEqual("right", await ContentInkSide(host, sut), "Then \"123\"");
			sut.TextReadingOrder = TextReadingOrder.DetectFromContent;
			Assert.AreEqual("right", await ContentInkSide(host, sut), "DetectFromContent");
			sut.TextReadingOrder = TextReadingOrder.UseFlowDirection;
			Assert.AreEqual("left", await ContentInkSide(host, sut), "UseFlowDirection again");
		}
		finally
		{
			WindowHelper.WindowContent = null;
		}
	}

	[TestMethod]
	[DataRow(TextReadingOrder.UseFlowDirection, "left,right")]
	[DataRow(TextReadingOrder.DetectFromContent, "left,left")]
	public async Task When_TextReadingOrder_FlowDirection_Changed(TextReadingOrder readingOrder, string sides)
	{
		// "123" in a box whose FlowDirection turns right to left: a box that reads in its FlowDirection follows it, one that
		// reads from its content keeps the direction it had.
		var sut = ContentAlignedBox(FlowDirection.LeftToRight, readingOrder, "123");

		try
		{
			var (host, _) = await Show(sut);
			var measured = await ContentInkSide(host, sut);
			sut.FlowDirection = FlowDirection.RightToLeft;
			measured += "," + await ContentInkSide(host, sut);
			Assert.AreEqual(sides, measured);
		}
		finally
		{
			WindowHelper.WindowContent = null;
		}
	}

	[TestMethod]
	[DataRow(TextReadingOrder.UseFlowDirection)]
	[DataRow(TextReadingOrder.DetectFromContent)]
	public async Task When_TextReadingOrder_PasswordBox_Keeps_Its_Place(TextReadingOrder readingOrder)
	{
		// A revealed "123" in a right-to-left PasswordBox stays at the right under either order.
		var sut = new PasswordBox
		{
			Width = 300,
			FontSize = 20,
			FlowDirection = FlowDirection.RightToLeft,
			PasswordRevealMode = PasswordRevealMode.Visible,
			TextReadingOrder = readingOrder,
			Password = "123",
			Foreground = new SolidColorBrush(Colors.Red),
			BorderThickness = new Thickness(0),
		};

		try
		{
			var (host, _) = await Show(sut);
			Assert.AreEqual("right", await ContentInkSide(host, sut));
		}
		finally
		{
			WindowHelper.WindowContent = null;
		}
	}

	[TestMethod]
	[DataRow(FlowDirection.LeftToRight, Hebrew, "right,left")]
	[DataRow(FlowDirection.RightToLeft, "abc", "left,right")]
	public async Task When_TextReadingOrder_TextAlignment_Changed_Kept_Direction(FlowDirection flowDirection, string strong, string sides)
	{
		// A box that reads in its FlowDirection keeps a strong character's direction for "123", until its TextAlignment
		// changes, which sets the FlowDirection's again (CTextBoxBase::OnTextAlignmentChanged calls OnBidiOptionsChanged).
		// The change happens without focus. With focus kept, WinUI's keyboard step (UpdateKeyboardLCID) then moves "123"
		// to the keyboard's side; Uno keeps the forced side (see When_TextReadingOrder_Focused_Keeps_Its_Side).
#if HAS_UNO
		using var _ = TextBoxCore.SetKeyboardRightToLeftForTesting(false);
#endif
		var sut = ContentAlignedBox(flowDirection, TextReadingOrder.UseFlowDirection, "");
		var other = new Button { Content = "x" };
		var panel = new StackPanel { Children = { sut, other } };

		try
		{
			var (host, _) = await Show(panel);
			sut.Focus(FocusState.Programmatic);
			await WindowHelper.WaitForIdle();
			sut.Text = strong;
			await WindowHelper.WaitForIdle();
			sut.Text = "123";
			other.Focus(FocusState.Programmatic);
			var measured = await ContentInkSide(host, sut);
			sut.TextAlignment = TextAlignment.Right;
			await WindowHelper.WaitForIdle();
			sut.TextAlignment = TextAlignment.DetectFromContent;
			measured += "," + await ContentInkSide(host, sut);
			Assert.AreEqual(sides, measured);
		}
		finally
		{
			WindowHelper.WindowContent = null;
		}
	}

	[TestMethod]
	[DataRow("Child")]
	[DataRow("Grandchild")]
	[DataRow("ContentControl")]
	public async Task When_TextReadingOrder_Kept_Direction_Survives_Reload(string removed)
	{
		// A box that reads in its inherited right-to-left FlowDirection, with "abc" then "123": the left-to-right direction
		// it keeps for "123" survives leaving the tree and coming back, whether the box itself, an element above it or a
		// page-like content is removed and added again.
		var sut = ContentAlignedBox(FlowDirection.RightToLeft, TextReadingOrder.UseFlowDirection, "abc");
		sut.ClearValue(FrameworkElement.FlowDirectionProperty);
		var inner = new Border { Child = sut };
		var content = new ContentControl { FlowDirection = FlowDirection.RightToLeft };
		var parent = new Border { FlowDirection = FlowDirection.RightToLeft };
		FrameworkElement root = removed == "ContentControl" ? content : parent;
		Action detach = removed == "ContentControl" ? () => content.Content = null : () => parent.Child = null;
		Action attach = removed switch
		{
			"Child" => () => parent.Child = sut,
			"Grandchild" => () => parent.Child = inner,
			_ => () => content.Content = inner,
		};
		if (removed == "Child")
		{
			inner.Child = null;
		}
		attach();

		try
		{
			var (host, _) = await Show(root);
			sut.Text = "123";
			var measured = await ContentInkSide(host, sut);
			detach();
			await WindowHelper.WaitForIdle();
			attach();
			await WindowHelper.WaitForLoaded(sut);
			measured += "," + await ContentInkSide(host, sut);
			Assert.AreEqual("left,left", measured);
		}
		finally
		{
			WindowHelper.WindowContent = null;
		}
	}

	[TestMethod]
	[DataRow(true)]
	[DataRow(false)]
	public async Task When_TextReadingOrder_TextAlignment_Changed_Between_Layouts(bool detached)
	{
		// "123" in a box that reads in its right-to-left FlowDirection, whose TextAlignment changes while that FlowDirection
		// is left to right for a moment: out of the tree (inherited) or within one layout (set). The change sends the
		// FlowDirection of that moment, and the one the box has at its next layout is sent again (CTextBoxView's
		// OnBidiOptionsChanged reads its formatting, which updates m_nFlowDirection), so "123" stays at the right.
		var sut = ContentAlignedBox(FlowDirection.RightToLeft, TextReadingOrder.UseFlowDirection, "123");
		if (detached)
		{
			sut.ClearValue(FrameworkElement.FlowDirectionProperty);
		}
		var parent = new Border { FlowDirection = FlowDirection.RightToLeft, Child = sut };

		try
		{
			var (host, _) = await Show(parent);
			var measured = await ContentInkSide(host, sut);
			if (detached)
			{
				parent.Child = null;
				await WindowHelper.WaitForIdle();
				sut.TextAlignment = TextAlignment.Right;
				sut.TextAlignment = TextAlignment.DetectFromContent;
				parent.Child = sut;
				await WindowHelper.WaitForLoaded(sut);
			}
			else
			{
				sut.FlowDirection = FlowDirection.LeftToRight;
				sut.TextAlignment = TextAlignment.Right;
				sut.TextAlignment = TextAlignment.DetectFromContent;
				sut.FlowDirection = FlowDirection.RightToLeft;
			}
			measured += "," + await ContentInkSide(host, sut);
			Assert.AreEqual("right,right", measured);
		}
		finally
		{
			WindowHelper.WindowContent = null;
		}
	}

	[TestMethod]
	public async Task When_TextReadingOrder_NumberBox_Kept_Direction_Survives_Reload()
	{
		// The same in a NumberBox, whose TextBox is never the element removed. "123" comes from its Value: Uno's NumberBox
		// writes its text from its Value again as it loads.
		var sut = new NumberBox { Width = 300, FontSize = 20, Foreground = new SolidColorBrush(Colors.Red), BorderThickness = new Thickness(0) };
		var parent = new Border { FlowDirection = FlowDirection.RightToLeft, Child = sut };

		try
		{
			var (host, _) = await Show(parent);
			var inputBox = FindTextBox(sut);
			Assert.IsNotNull(inputBox, "The NumberBox should hold a TextBox.");
			inputBox.TextAlignment = TextAlignment.DetectFromContent;
			inputBox.Text = "abc";
			await WindowHelper.WaitForIdle();
			sut.Value = 123;
			var measured = await ContentInkSide(host, inputBox);
			parent.Child = null;
			await WindowHelper.WaitForIdle();
			parent.Child = sut;
			await WindowHelper.WaitForLoaded(sut);
			measured += "," + await ContentInkSide(host, inputBox);
			Assert.AreEqual("left,left", measured);
		}
		finally
		{
			WindowHelper.WindowContent = null;
		}
	}

	[TestMethod]
	public async Task When_TextReadingOrder_Laid_Out_Before_Load_Keeps_Its_Side()
	{
		// A left-to-right box that reads in its FlowDirection, laid out before it is in the tree with Hebrew, then given
		// "123" and loaded in a left-to-right parent: its FlowDirection never changed, so "123" keeps the Hebrew's side.
		var sut = ContentAlignedBox(FlowDirection.LeftToRight, TextReadingOrder.UseFlowDirection, Hebrew);
		sut.ApplyTemplate();
		sut.Measure(new Size(300, 100));
		sut.Text = "123";

		try
		{
			var (host, _) = await Show(sut);
			Assert.AreEqual("right", await ContentInkSide(host, sut));
		}
		finally
		{
			WindowHelper.WindowContent = null;
		}
	}

#if HAS_UNO
	[TestMethod]
	public async Task When_TextReadingOrder_Typed_Into_Empty_Box()
	{
		// An empty right-to-left box that reads in its FlowDirection, focused with a left-to-right keyboard, takes the
		// keyboard's direction, so typed "123" stays at the left after focus leaves. WinUI does the same through
		// CTextBoxBase::SetParagraphDirectionIfEmpty.
		using var _ = TextBoxCore.SetKeyboardRightToLeftForTesting(false);
		var sut = ContentAlignedBox(FlowDirection.RightToLeft, TextReadingOrder.UseFlowDirection, "");
		var other = new Button { Content = "x" };
		var panel = new StackPanel { Children = { sut, other } };

		try
		{
			var (host, _) = await Show(panel);
			sut.Focus(FocusState.Programmatic);
			await WindowHelper.WaitForIdle();
			await KeyboardHelper.InputText("123", sut);
			var measured = await ContentInkSide(host, sut);
			other.Focus(FocusState.Programmatic);
			measured += "," + await ContentInkSide(host, sut);
			Assert.AreEqual("left,left", measured);
		}
		finally
		{
			WindowHelper.WindowContent = null;
		}
	}

	[TestMethod]
	public async Task When_TextReadingOrder_Focused_Keeps_Its_Side()
	{
		// "123" in a right-to-left box that reads in its FlowDirection stays at the right when the box takes focus with a
		// left-to-right keyboard. WinUI moves it to the left (measured with an English layout only). By WinUI's source, on
		// focus CTextBoxBase::UpdateKeyboardLCID tells RichEdit the keyboard's language, so it likely follows the keyboard.
		using var _ = TextBoxCore.SetKeyboardRightToLeftForTesting(false);
		var sut = ContentAlignedBox(FlowDirection.RightToLeft, TextReadingOrder.UseFlowDirection, "123");

		try
		{
			var (host, _) = await Show(sut);
			var measured = await ContentInkSide(host, sut);
			sut.Focus(FocusState.Programmatic);
			measured += "," + await ContentInkSide(host, sut);
			Assert.AreEqual("right,right", measured);
		}
		finally
		{
			WindowHelper.WindowContent = null;
		}
	}
#endif
}
