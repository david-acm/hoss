using Hoss.Ui.Components;
using Microsoft.AspNetCore.Components;

namespace Hoss.UiTests.Components;

/// <summary>Moving the focus is a nicety: an element the browser can't reach (a prerender, a lost circuit) leaves the page as it is.</summary>
public sealed class FocusingShould
{
  [Fact]
  public async Task LeaveThePageAsItIsWhenTheElementCannotTakeTheFocus()
  {
    var focusing = () => Focusing.TryAsync(default(ElementReference));

    await focusing.Should().NotThrowAsync();
  }
}
