#nullable enable

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Uno.UI.Extensions;

// Published Uno.UI.HotDesign builds bind to these members in Uno.UI; the helpers now live in Uno.UI.Extras (VisualTreeExtensions).
// Remove this type once Uno.Sdk pins a HotDesign built after that move.
[EditorBrowsable(EditorBrowsableState.Never)]
public static class ViewExtensions
{
	public static T? FindFirstAncestor<T>(DependencyObject? reference)
		=> reference is null ? default : VisualTreeHelper.EnumerateVisualTreeAncestors(reference).OfType<T>().FirstOrDefault();

	public static T? FindFirstDescendant<T>(DependencyObject? reference)
		=> EnumerateDescendants(reference).OfType<T>().FirstOrDefault();

	public static T? FindFirstDescendant<T>(DependencyObject? reference, Func<T, bool> predicate)
		=> EnumerateDescendants(reference).OfType<T>().FirstOrDefault(predicate);

	public static IEnumerable<DependencyObject> EnumerateDescendants(DependencyObject? reference)
		=> reference is null ? [] : VisualTreeHelper.EnumerateDescendants(reference);
}
