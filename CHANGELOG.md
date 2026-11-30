# Changelog

All versions of MgSO4 AR Sim. The same list is in the app under Settings > Update history.

## 2.0.0 (2026-11-30)

Research tools for the RCT, progress history, an offline study guide, new fonts, design fixes and a full self-test of every button.

### Added
- Study questionnaires: the Learning Self-Efficacy Scale (12 statements) and the Clinical Reasoning Scale (16 statements), before and after (Beta).
- Pilot feedback form for pilot students (Beta).
- Study phase (Pilot or Main study) on the Participant page and in the data files.
- Control group lock: the AR simulation, lessons and practice are closed for the control group.
- SPSS export with a codebook, for the research team.
- What's new page that explains each research feature and why it was added.
- Screenshot and share button on every page and in the AR simulation (Bedside design only).
- My progress: a score trend for each test and the scenario, every saved attempt, and for each attempt what went well and what to work on, with a link to the Learn topic to review. Show suggestions in Settings turns the suggestions off.
- Study guide: type a question and see the matching passages from Learn, the scenario feedback and How to use, each with its source. It works offline and is off during the pre-test and post-test.
- Hint button in the AR scenario that gives the principle behind a step without the answer. Hints you open are saved with your results, and Settings can hide the button.
- Update history in Settings, and a panel that shows once after each update.

### Changed
- New fonts: IBM Plex Sans for English and IBM Plex Sans Arabic for Arabic.
- Researcher PIN: 5 wrong tries lock it for 30 seconds, and the default PIN must be changed on first use.
- Participant IDs accept letters, digits, "-" and "_" and are saved in capitals.
- Data files have a new study_phase column. Files from older versions are kept as *_v1.csv.
- Layout: one margin for every card, Arabic screens mirrored correctly, larger labels in the 3D scene.

### Fixed
- Slider knobs, switches and chips are no longer stretched.
- Arabic words no longer run together, and page titles no longer sit next to the icons.
- Scenario: a second tap after a wrong answer, an empty multi-select answer, a seizure timer that changed the next step's vitals, and overlapping reflex tests.
- If the camera is refused or missing, the simulation opens in 3D instead of a black screen.
- Pump and monitor numbers use a dot as decimal point in every language.
- A results file left empty after a crash gets its header again.

### Removed
- The Inter font, replaced by IBM Plex.

### Downloads
- MgSO4_AR_Sim_v2.0.0.apk: Android app, Bedside design (can switch to Classic in Settings)
- MgSO4_AR_Sim_Classic_v2.0.0.apk: Android app, Classic design only (installs next to the other app)
- MgSO4_AR_Sim_Desktop_v2.0.0.zip: Windows presentation version, Bedside design (unzip, run MgSO4_AR_Sim.exe; 3D view, no AR)

### Notes for the research team
- The Clinical Reasoning Scale items are placeholders until the team adds the validated wording; the self-efficacy and pilot forms are marked Beta.
- The researcher PIN is still 2026 on first use; the app asks for a new one on first unlock.
- Tested on Windows with an automatic tap test of every page and scenario step (both apps, English and Arabic, no errors). Not yet tested on a phone.

## 1.1.3 (2026-11-28)

Bug fixes from a code review, released as the packages of 28 November.

### Fixed
- Answer options are shuffled in each session, so the correct answer is no longer usually the first one.
- Results: a backup when results are deleted, guests see only their own rows, Gregorian dates on Arabic phones, and no double scoring in the practice quiz.
- Settings are saved once when a slider is released, so the sliders no longer stutter.
- Arabic text uses a clear system font on Windows and Android, and the slider knob is round.

### Downloads
- MgSO4_AR_Sim_v1.1.3.apk
- MgSO4_AR_Sim_Classic_v1.1.3.apk
- MgSO4_AR_Sim_Desktop_v1.1.3.zip
- MgSO4_AR_Sim_Classic_Desktop_v1.1.3.zip

## 1.1.2 (2026-11-28)

Bug fixes.

### Fixed
- The AR mode button and the toxicity heading stay on one line in Arabic.
- Participant IDs and groups are written safely to the CSV files, so a spreadsheet cannot read them as formulas.

## 1.1.1 (2026-11-28)

Bug fixes.

### Fixed
- The Exit full screen button is easy to read on any background.
- Arabic labels keep their line wrapping.

## 1.1.0 (2026-11-28)

The research team's feedback round: a new Bedside design and a separate Classic app, Settings, Arabic, and a longer scenario.

### Added
- Bedside design, with a Settings switch back to the Classic design.
- Classic app as a separate install with the original design.
- Settings page: language, appearance (light, dark, auto), text size, sounds and haptics with strength sliders, speed, AR mode, labels, reduce motion, keep screen on and reset.
- Arabic language for the whole app.
- Soft click sounds on buttons.
- Full-screen mode for the AR view.
- Nine new scenario steps from the clinical checklist (31 steps in total).
- Case briefing, study checklist with completion times, and a researcher PIN for the results tools.

### Changed
- The AR Clinical Simulation tile comes after the Knowledge Test.
- The simulation waits for Next and has a Replay button and a slow pace option.
- Results and How to use pages rewritten, with plainer text across the app.

### Fixed
- The orange line in the toxicity explorer no longer shakes.
- The demo video ends with a closing card instead of stopping abruptly.

## 1.0.0 (2026-11-19)

First release.

### Added
- First release: a 22-step AR clinical scenario with live vital signs on a 3D bedside.
- Toxicity explorer and patellar reflex test.
- Learn (10 topics), dose calculation practice and the knowledge test (pre-test, post-test, practice).
- Results saved as CSV files for SPSS, with participant ID and group.
- Surface AR (ARCore), printed marker (Vuforia) and a 3D view for phones without AR.
