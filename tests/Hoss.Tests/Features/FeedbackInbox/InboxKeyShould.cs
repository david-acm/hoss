using Hoss.Features.FeedbackInbox;

namespace Hoss.Tests.Features.FeedbackInbox;

public class InboxKeyShould
{
  private const string Key = "k3y-0f-the-inb0x-that-is-long-enough-for-anyone-0123456789";

  [Fact]
  public void Open_the_inbox_with_the_configured_key() =>
    InboxKey.Opens(Key, Key).Should().BeTrue();

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("k3y-0f-the-inb0x")]
  [InlineData("k3y-0f-the-inb0x-that-is-long-enough-for-anyone-0123456788")]
  [InlineData("k3y-0f-the-inb0x-that-is-long-enough-for-anyone-0123456789-and-more")]
  [InlineData("K3Y-0F-THE-INB0X-THAT-IS-LONG-ENOUGH-FOR-ANYONE-0123456789")]
  public void Stay_shut_for_any_other_key(string? given) =>
    InboxKey.Opens(Key, given).Should().BeFalse();

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("                                        ")]
  [InlineData("0123456789012345678901234567890")]   // 31 characters
  public void Be_off_without_a_key_of_at_least_32_characters(string? configured)
  {
    InboxKey.IsOn(configured).Should().BeFalse();
    InboxKey.Opens(configured, configured).Should().BeFalse("an inbox that is off opens for nobody, not even with its own short key");
  }

  [Fact]
  public void Be_on_with_a_key_of_32_characters()
  {
    const string shortest = "01234567890123456789012345678901";

    InboxKey.IsOn(shortest).Should().BeTrue();
    InboxKey.Opens(shortest, shortest).Should().BeTrue();
  }

  [Fact]
  public void Ignore_a_trailing_newline_from_the_secret_store() =>
    InboxKey.Opens(Key + "\n", Key).Should().BeTrue("a secret pasted with its line end is still the same key");
}
