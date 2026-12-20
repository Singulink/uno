using System.Threading.Tasks;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Uno.UI.RuntimeTests.Helpers;
using static Private.Infrastructure.TestServices;

namespace Uno.UI.RuntimeTests.Tests.Windows_UI_Xaml_Controls;

[TestClass]
[RunsOnUIThread]
public class Given_Popup_Cursor
{
	[TestMethod]
	// Reads Uno's resolved cursor; WinUI picks it by walking visual parents (CInputServices::UpdateCursor), so a popup's
	// child never reaches the Popup's ancestors there.
	[PlatformCondition(ConditionMode.Exclude, RuntimeTestPlatforms.WinAppSDK)]
	public async Task When_Popup_Ancestor_Sets_A_Cursor_Then_Popup_Content_Does_Not_Take_It()
	{
		var inTree = new Border { Width = 20, Height = 20 };
		var inPopup = new Border { Width = 20, Height = 20 };
		var popup = new Popup { Child = inPopup };
		var host = new HandCursorBorder
		{
			Width = 100,
			Height = 100,
			Child = new Grid { Children = { inTree, popup } },
		};

		await UITestHelper.Load(host);
		try
		{
			popup.IsOpen = true;
			await UITestHelper.WaitForLoaded(inPopup);

#if HAS_UNO
			Assert.AreEqual(InputSystemCursorShape.Hand, inTree.CalculatedFinalCursor, "premise: an element in the tree takes its ancestor's cursor");
			Assert.AreNotEqual(InputSystemCursorShape.Hand, inPopup.CalculatedFinalCursor, "The popup's content should not take the cursor of the Popup's ancestor.");
#endif
		}
		finally
		{
			popup.IsOpen = false;
			WindowHelper.WindowContent = null;
		}
	}

	private sealed class HandCursorBorder : Border
	{
		public HandCursorBorder() => ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.Hand);
	}
}
