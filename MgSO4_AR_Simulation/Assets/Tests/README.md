# EditMode tests

Unit tests for the logic behind the research data: the results CSV files, questionnaire
scoring and the SPSS export, My progress feedback, the Study guide search, Arabic shaping,
the translation files, the scenario data and the update history.

The tests are in `Assets/Tests/Editor`. They have no assembly definition, so Unity compiles
them into `Assembly-CSharp-Editor`, which can see the app scripts in `Assembly-CSharp`.
Like the app scripts they only compile when the `MGSO4_READY` define is set (the
bootstrap step sets it).

## Run in the Editor

1. Open the project in Unity.
2. Window > General > Test Runner.
3. Select the **EditMode** tab and click **Run All**.

## Run from the command line

```
Unity -batchmode -projectPath <project folder> -runTests -testPlatform EditMode -testResults <folder>/editmode-results.xml -logFile <folder>/editmode.log
```

Do not add `-quit`: Unity quits by itself when the tests finish. The exit code is 0 when
every test passed, 2 when a test failed and 3 or more when the run could not start. The
results file is NUnit XML.

## Notes

- Results files are written to a new temporary folder for each test
  (`ResultsStore.FolderOverride`), never to the real results on the computer.
- Tests that change the participant, the language or the culture put the old value back
  afterwards.
- `NewestRelease_MatchesPlayerSettingsBundleVersion` is inconclusive (not failed) until
  MgSO4Builder has set the player version once.
