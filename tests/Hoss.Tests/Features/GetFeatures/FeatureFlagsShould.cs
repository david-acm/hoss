using Hoss.Features.GetFeatures;

namespace Hoss.Tests.Features.GetFeatures;

/// <summary>
/// The flags as a process sees them: the defaults until a source says otherwise (shipped features on, new ones off), a
/// name the source leaves out keeps its default, a name nobody defined is off and ignored.
/// </summary>
public class FeatureFlagsShould
{
  [Fact]
  public void Keep_the_shipped_features_on_and_the_new_ones_off_by_default()
  {
    HossFeatures.Defaults.Should().Equal(new Dictionary<string, bool>
    {
      ["ThemeSounds"] = true,
      ["Music"] = true,
      ["Christmas"] = true,
      ["LearnMode"] = false,
      ["TapAndSee"] = false,
      ["BidHint"] = false,
      ["TrickHint"] = false,
      ["QuickReactions"] = false,
      ["Series"] = false,
      ["Records"] = false,
      ["BotVoices"] = false,
      ["SeeTheHands"] = false,
      ["HardBot"] = false,
      ["Spanish"] = false,
      ["TipJar"] = false,
      ["RatingPrompt"] = false,
      ["PushPayload"] = false,
      ["RateLimits"] = true,
      ["FamilyInvite"] = false,
      ["WaitingMessages"] = false,
    });
  }

  [Fact]
  public void Start_at_the_defaults()
  {
    var flags = new FeatureFlags();

    flags.All.Should().Equal(HossFeatures.Defaults);
    flags.IsOn(HossFeatures.Music).Should().BeTrue();
    flags.IsOn(HossFeatures.HardBot).Should().BeFalse();
  }

  [Fact]
  public void Read_a_name_nobody_defined_as_off()
  {
    new FeatureFlags().IsOn("NoSuchFeature").Should().BeFalse();
  }

  [Fact]
  public void Take_a_sources_values_and_say_they_changed()
  {
    var flags = new FeatureFlags();
    var changes = 0;
    flags.Changed += () => changes++;

    var changed = flags.Set(new Dictionary<string, bool> { [HossFeatures.Music] = false, [HossFeatures.HardBot] = true });

    changed.Should().BeTrue();
    changes.Should().Be(1, "one change event per set, however many flags moved");
    flags.IsOn(HossFeatures.Music).Should().BeFalse();
    flags.IsOn(HossFeatures.HardBot).Should().BeTrue();
  }

  [Fact]
  public void Keep_the_default_of_a_flag_the_source_leaves_out()
  {
    var flags = new FeatureFlags();
    flags.Set(new Dictionary<string, bool> { [HossFeatures.Music] = false });

    flags.Set(new Dictionary<string, bool> { [HossFeatures.HardBot] = true });

    flags.IsOn(HossFeatures.Music).Should().BeTrue("a flag no longer set is back at its default");
    flags.IsOn(HossFeatures.ThemeSounds).Should().BeTrue();
  }

  [Fact]
  public void Ignore_a_name_it_does_not_know()
  {
    var flags = new FeatureFlags();

    var changed = flags.Set(new Dictionary<string, bool> { ["NoSuchFeature"] = true });

    changed.Should().BeFalse();
    flags.All.Keys.Should().Equal(HossFeatures.Defaults.Keys);
    flags.IsOn("NoSuchFeature").Should().BeFalse();
  }

  [Fact]
  public void Say_nothing_when_the_values_are_what_it_already_has()
  {
    var flags = new FeatureFlags();
    var changes = 0;
    flags.Changed += () => changes++;

    flags.Set(HossFeatures.Defaults).Should().BeFalse();

    changes.Should().Be(0);
  }
}
