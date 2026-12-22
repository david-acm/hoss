using Hoss.Ui.Pages.Legal;

namespace Hoss.UiTests.Legal;

/// <summary>
/// The repository's LICENSE (owner's decision): the operator the privacy policy names keeps all rights, and third-party
/// parts, such as the fonts, stay under their own licences.
/// </summary>
public sealed class LicenseShould
{
  [Fact]
  public void KeepAllRightsForTheOperatorThePolicyNames()
  {
    License().Should().Contain($"Copyright (c) 2026 {OwnerDetails.OperatorName}. All rights reserved.");
  }

  [Fact]
  public void LeaveThirdPartyPartsUnderTheirOwnLicences()
  {
    License().Should().Contain("Third-party").And.Contain("fonts").And.Contain("their own licences");
  }

  private static string License()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Combine(dir.FullName, "Hoss.sln")))
        return File.ReadAllText(Path.Combine(dir.FullName, "LICENSE"));
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }
}
