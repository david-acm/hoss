# Recorded bot games

These files hold every move of the games `BotReplayShould` plays on every pull request. The bots must play them again
move for move, so a refactor that changes how a bot bids or plays in them fails the test. A file is named after the
bots in seats 0 to 3 (0 and 2 are partners). Each line is one hand and ends with the score.

## When the test fails

- **You only meant to tidy the code:** the change altered a decision. Fix the code and leave these files alone. The
  message names the first game, hand and move that differ.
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
