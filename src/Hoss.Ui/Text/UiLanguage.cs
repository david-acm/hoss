namespace Hoss.Ui.Text;

public sealed class UiLanguage
{
  public Language Current { get; private set; } = Language.English;

  public Words Words => Words.For(Current);

  public event Action? Changed { add { } remove { } }

  public event Action<Language>? Picked { add { } remove { } }

  public void Use(Language language) => throw new NotImplementedException();

  public void Pick(Language language) => throw new NotImplementedException();
}
