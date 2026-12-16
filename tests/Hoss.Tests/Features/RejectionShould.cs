using System.Runtime.CompilerServices;
using Hoss.Domain;
using Hoss.Features;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hoss.Tests.Features;

/// <summary>
/// A rule error's 400 (docs/decisions/0010-server-sends-results.md): the title stays the rule's name, which the app words
/// itself; the detail is a plain English sentence, which an app shows only for a title it does not know (a rule error added
/// after it was built) instead of "Something went wrong (400)".
/// </summary>
public class RejectionShould
{
  private static readonly Type[] RuleErrors =
  [
    .. typeof(IHossError).Assembly.GetTypes()
      .Where(t => typeof(IHossError).IsAssignableFrom(t) && t is { IsInterface: false, IsAbstract: false })
      .OrderBy(t => t.Name, StringComparer.Ordinal),
  ];

  public static TheoryData<string> Names => [.. RuleErrors.Select(t => t.Name)];

  private static Microsoft.AspNetCore.Mvc.ProblemDetails Problem(IHossError error) =>
    Rejection.From([error], gameId: 7, NullLogger<Rejection>.Instance)!.ProblemDetails;

  [Fact]
  public void Keep_the_rule_name_as_the_title_and_word_the_detail_plainly()
  {
    var problem = Problem(new NotYourTurn(new PlayerId(2), new Seat(1)));

    problem.Status.Should().Be(400);
    problem.Title.Should().Be(nameof(NotYourTurn));
    problem.Detail.Should().Be("It's not your turn.");
  }

  [Theory]
  [MemberData(nameof(Names))]
  public void Word_every_rule_error_in_a_plain_sentence(string name)
  {
    var error = (IHossError)RuntimeHelpers.GetUninitializedObject(RuleErrors.Single(t => t.Name == name));

    var detail = Problem(error).Detail;

    detail.Should().NotBeNullOrWhiteSpace().And.NotBe("That move isn't allowed right now.", "each rule has its own sentence").And.EndWith(".").And.NotContain("{").And.NotContain(name,
      "a sentence for a person, not the record's ToString");
  }

  [Fact]
  public void Never_put_the_players_own_words_in_the_detail()
  {
    // PlayerNameTaken carries the name; the sentence stays the same for every name (nothing a player typed is echoed).
    Problem(new PlayerNameTaken("Ana")).Detail.Should().Be(Problem(new PlayerNameTaken("Bo")).Detail).And.NotContain("Ana");
  }
}
