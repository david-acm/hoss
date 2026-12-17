using Hoss.Domain;

namespace Hoss.Tests.Domain;

/// <summary>
/// The rules for a name a person types (PlayerName): what is cleaned silently, what is too long, and what the short
/// blocklist turns down. JoinGame's decider is the one place a typed name is stored, and the app checks the same function
/// before it sends.
/// </summary>
public class PlayerNameShould
{
  [Theory]
  [InlineData("Ann", "Ann")]
  [InlineData("  Ann  ", "Ann")]
  [InlineData("Ann   Marie", "Ann Marie")]
  [InlineData("Ann\tMarie\n", "Ann Marie")]
  [InlineData("Ann\u00A0\u2003Marie", "Ann Marie")]
  public void Collapse_every_run_of_whitespace_to_one_space_and_trim(string typed, string stored) =>
    PlayerName.Normalize(typed).Should().Be(stored);

  [Theory]
  [InlineData("A\u200Bnn", "Ann")]                  // zero-width space
  [InlineData("A\u200Dnn\uFEFF", "Ann")]            // zero-width joiner, byte order mark
  [InlineData("\u202EnnA", "nnA")]                  // right-to-left override
  [InlineData("\u202Ann\u202C", "nn")]              // embedding .. pop
  [InlineData("\u2066Ann\u2069", "Ann")]            // isolates
  [InlineData("An\u0007n\u0000", "Ann")]            // control characters
  [InlineData("Ann\U000E0041", "Ann")]              // a tag character, outside the basic plane
  public void Strip_control_and_format_characters_silently(string typed, string stored) =>
    PlayerName.Normalize(typed).Should().Be(stored);

  [Fact]
  public void Compose_letters_and_their_accents_into_one_character()
  {
    var name = PlayerName.Normalize("Jose\u0301");

    name.Should().Be("Jos\u00E9");
    name.Length.Should().Be(4);
  }

  [Fact]
  public void Treat_null_as_empty() => PlayerName.Normalize(null).Should().BeEmpty();

  [Theory]
  [InlineData("")]
  [InlineData("\u200B\u202E")]
  public void Require_a_name(string typed) =>
    PlayerName.Check(PlayerName.Normalize(typed)).Should().Be(new PlayerNameRequired());

  [Fact]
  public void Accept_thirty_characters() => PlayerName.Check(new string('a', 30)).Should().BeNull();

  [Fact]
  public void Turn_down_thirty_one_characters() =>
    PlayerName.Check(new string('a', 31)).Should().Be(new PlayerNameTooLong(31, 30));

  [Fact]
  public void Count_an_emoji_with_a_skin_tone_as_one_character()
  {
    var thumbs = string.Concat(Enumerable.Repeat("\U0001F44D\U0001F3FD", 15));   // 15 text elements, 60 code units

    PlayerName.Check(thumbs).Should().BeNull();
  }

  [Fact]
  public void Count_a_letter_and_its_accents_as_one_character()
  {
    var name = string.Concat(Enumerable.Repeat("q\u0301", 30));   // no composed form: 30 text elements, 60 code units

    PlayerName.Check(PlayerName.Normalize(name)).Should().BeNull();
  }

  [Fact]
  public void Turn_down_more_than_sixty_code_units_even_within_thirty_characters()
  {
    var name = string.Concat(Enumerable.Repeat("q\u0301\u0302", 21));   // 21 text elements, 63 code units

    PlayerName.Check(PlayerName.Normalize(name)).Should().Be(new PlayerNameTooLong(21, 30));
  }

  [Theory]
  [InlineData("shit")]
  [InlineData("Shit")]
  [InlineData("Big Shit")]
  [InlineData("sh1t")]
  [InlineData("b1tch")]
  [InlineData("B.I.T.C.H")]
  [InlineData("f u c k")]
  [InlineData("fuck-you")]
  [InlineData("Mr_Asshole")]
  [InlineData("a55hole")]
  [InlineData("a55h0le")]
  [InlineData("@sshole")]
  [InlineData("dickhead")]
  [InlineData("puta")]
  [InlineData("PUTO")]
  [InlineData("Cabrón")]
  [InlineData("pendejo")]
  [InlineData("la mierda")]
  [InlineData("gilipollas")]
  [InlineData("hijo de puta")]
  [InlineData("maricón")]
  public void Turn_down_a_name_with_a_word_on_the_list(string name) =>
    PlayerName.Check(PlayerName.Normalize(name)).Should().Be(new PlayerNameNotAllowed());

  [Theory]
  [InlineData("xxfaggotxx")]
  [InlineData("TheNiggaKing")]
  public void Turn_down_the_worst_slurs_anywhere_in_a_name(string name) =>
    PlayerName.Check(PlayerName.Normalize(name)).Should().Be(new PlayerNameNotAllowed());

  [Theory]
  [InlineData("Scunthorpe")]
  [InlineData("Cassandra")]
  [InlineData("Matsushita")]
  [InlineData("Dick")]
  [InlineData("Dick Van Dyke")]
  [InlineData("Hancock")]
  [InlineData("Cockburn")]
  [InlineData("Sussex")]
  [InlineData("Assunta")]
  [InlineData("Kike")]
  [InlineData("Concha")]
  [InlineData("Computadora")]
  [InlineData("Disputa")]
  [InlineData("Retardo")]
  [InlineData("Ana Pérez")]
  [InlineData("Player 3")]
  [InlineData("\U0001F44D")]
  public void Let_an_innocent_name_through(string name) =>
    PlayerName.Check(PlayerName.Normalize(name)).Should().BeNull();

  [Fact]
  public void Keep_the_blocklist_short() => PlayerName.BlocklistSize.Should().BeInRange(20, 100);
}
