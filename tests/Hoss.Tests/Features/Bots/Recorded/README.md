# Recorded bot games

These files hold every move of the games `BotReplayShould` plays on every pull request. The bots must play them again
move for move, so a refactor that changes how a bot bids or plays in them fails the test. A file is named after the
bots in seats 0 to 3 (0 and 2 are partners). Each line is one hand and ends with the score.

Some games were picked because they hold a move the others don't, like Medium's Double Hoss. Keep those when you change
the list in `BotReplayShould`.

## When the test fails

- **You only meant to tidy the code:** the change altered a decision. Fix the code and leave these files alone. The
  message names the first game, hand and move that differ.
- **You only changed the order or the number of random draws:** Easy and Hard play by dice, so drawing them in another
  order, drawing one more, or listing cards in another order gives other games that are just as good. So does storing one
  more event in a hand, because a turn's dice are seeded from the number of events. Keep the old order if you can. If
  you can't, make that one change in a pull request of its own, record the games again there and run the strength tests.
- **You meant to change how a bot plays:** record the games again and commit the files in the same pull request:

  ```sh
  HOSS_RECORD_BOT_GAMES=1 dotnet test tests/Hoss.Tests --filter FullyQualifiedName~BotReplayShould
  ```

  Then check that the bots still play well, because these files only show that they play the same:

  ```sh
  dotnet test tests/Hoss.Tests --filter Category=BotStrength
  ```

The rules, the shuffle and the seeds that a bot's turn takes from the game are part of these games too, so a deliberate
change to any of them also means recording again.

A new version of .NET may need the same: a seed isn't promised to give the same random numbers there.
