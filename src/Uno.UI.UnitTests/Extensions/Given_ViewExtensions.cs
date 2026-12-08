#nullable enable

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Uno.UI.Extensions;

namespace Uno.UI.Tests.Extensions
{
	// Published Uno.UI.HotDesign builds bind to Uno.UI.Extensions.ViewExtensions in Uno.UI by name and exact signature:
	// a member renamed, moved or changed fails them at run time.
	[UITestClass]
	public class Given_ViewExtensions
	{
		private static Type ViewExtensionsType
			=> typeof(UIElement).Assembly.GetType("Uno.UI.Extensions.ViewExtensions", throwOnError: false)
				?? throw new AssertFailedException("Uno.UI has no Uno.UI.Extensions.ViewExtensions.");

		[TestMethod]
		public void When_Bound_By_Published_Binaries_Then_Type_Is_Public_Static_And_Hidden()
		{
			var type = ViewExtensionsType;

			Assert.IsTrue(type.IsPublic && type.IsAbstract && type.IsSealed, "a public static class");
			Assert.AreEqual(EditorBrowsableState.Never, type.GetCustomAttribute<EditorBrowsableAttribute>()?.State);
		}

		[TestMethod]
		public void When_Bound_By_Published_Binaries_Then_Signatures_Are_Exact()
		{
			var methods = ViewExtensionsType.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);

			CollectionAssert.AreEquivalent(
				new[]
				{
					"T FindFirstAncestor<T>(Microsoft.UI.Xaml.DependencyObject)",
					"T FindFirstDescendant<T>(Microsoft.UI.Xaml.DependencyObject)",
					"T FindFirstDescendant<T>(Microsoft.UI.Xaml.DependencyObject, System.Func<T, System.Boolean>)",
					"System.Collections.Generic.IEnumerable<Microsoft.UI.Xaml.DependencyObject> EnumerateDescendants(Microsoft.UI.Xaml.DependencyObject)",
				},
				methods.Select(Describe).ToArray());

			foreach (var method in methods)
			{
				// Plain static methods: as extension methods, a call such as element.FindFirstDescendant<T>() would be
				// ambiguous with Uno.UI.Extras' VisualTreeExtensions (CS0121).
				Assert.IsFalse(method.IsDefined(typeof(ExtensionAttribute)), $"{method.Name} is not an extension method");
				foreach (var parameter in method.GetGenericArguments())
				{
					Assert.AreEqual(GenericParameterAttributes.None, parameter.GenericParameterAttributes, $"{method.Name}<{parameter.Name}> has no constraint");
					Assert.IsEmpty(parameter.GetGenericParameterConstraints(), $"{method.Name}<{parameter.Name}> has no constraint");
				}
			}
		}

		[TestMethod]
		public void When_Called_Then_Walks_The_Visual_Tree()
		{
			var leaf = new TextBlock();
			var panel = new StackPanel { Children = { leaf } };
			var root = new Border { Child = panel };

			Assert.AreSame(root, Invoke("FindFirstAncestor", typeof(Border), leaf));
			Assert.IsNull(Invoke("FindFirstAncestor", typeof(Border), (object?)null));
			Assert.AreSame(leaf, Invoke("FindFirstDescendant", typeof(TextBlock), root));
			Assert.AreSame(leaf, Invoke("FindFirstDescendant", typeof(FrameworkElement), root, new Func<FrameworkElement, bool>(x => x is TextBlock)));
			CollectionAssert.AreEqual(new DependencyObject[] { panel, leaf }, ((IEnumerable<DependencyObject>)Invoke("EnumerateDescendants", null, root)!).ToArray());
			Assert.IsFalse(((IEnumerable<DependencyObject>)Invoke("EnumerateDescendants", null, (object?)null)!).Any());

			// Uno.UI.Extras' extension methods stay the only ones such a call binds to.
			Assert.AreSame(leaf, root.FindFirstDescendant<TextBlock>());
		}

		private static object? Invoke(string name, Type? typeArgument, params object?[] arguments)
		{
			var method = ViewExtensionsType
				.GetMethods(BindingFlags.Public | BindingFlags.Static)
				.Single(m => m.Name == name && m.GetParameters().Length == arguments.Length);
			return (typeArgument is null ? method : method.MakeGenericMethod(typeArgument)).Invoke(null, arguments);
		}

		private static string Describe(MethodInfo method)
		{
			var generics = method.IsGenericMethodDefinition ? $"<{string.Join(", ", method.GetGenericArguments().Select(Name))}>" : "";
			return $"{Name(method.ReturnType)} {method.Name}{generics}({string.Join(", ", method.GetParameters().Select(p => Name(p.ParameterType)))})";

			static string Name(Type type)
				=> type.IsGenericParameter ? type.Name
				: type.IsGenericType ? $"{type.Namespace}.{type.Name[..type.Name.IndexOf('`')]}<{string.Join(", ", type.GetGenericArguments().Select(Name))}>"
				: type.FullName!;
		}
	}
}
