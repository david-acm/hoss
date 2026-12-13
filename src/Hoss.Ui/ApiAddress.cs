using Microsoft.AspNetCore.Components;

namespace Hoss.Ui;

public sealed record ApiAddress
{
  public ApiAddress(Uri? configured) => throw new NotImplementedException();

  public Uri For(NavigationManager navigation) => throw new NotImplementedException();
}
