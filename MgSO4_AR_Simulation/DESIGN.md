# MgSO4 AR Sim: design direction

Subject: a bedside training tool for nursing students learning to give magnesium sulfate for eclampsia, used in a research study. Its world is the patient monitor, the medication chart and the ward. The app should feel like a calm, trustworthy clinical instrument, not a marketing site.

## Tokens

Light (default)
- Saline (page background) #EEF4F5
- Chart (surfaces, cards) #FFFFFF
- Ink (titles, body text) #13324A, secondary text #5B7285
- Magnesium teal (primary actions, selected states) #0C8A80
- Monitor green (normal vitals, completed steps) #23A866
- Amber (warnings, toxicity rising) #E0851C
- Alert red (danger only) #D2453F
- Hairline #D8E3E7

Dark (monitor screen)
- Background #0C1922, surfaces #13242F, raised #1A303D
- Text #E2EDF1, secondary #93A8B5
- Teal #2DB5A9, green #3CCB84, amber #F0A13C, red #EE6A63, hairline #24404F

Type: Inter (bundled). Arabic falls back to the phone's Arabic system font.
Scale (px at 1080 wide): 64 page title, 44 section title, 36 card title, 30 body, 26 secondary, 22 caption. Weights: bold for titles only, regular for body. Sentence case everywhere. No all-caps labels, no eyebrow labels above headings.

Radii by hierarchy: 32 bottom sheet, 24 cards, 16 inputs and small tiles, pill for chips and segmented controls.
Shadows only on the light theme and only under raised surfaces. No gradient washes except the one signature element.

## The one memorable element: the bedside monitor

The Home header is a small bedside monitor for the simulation patient, not a gradient banner. It is a dark monitor panel in both themes (#0C1922), with the app title in small text at the top left, "Mrs. Amal, 24 y, G2 P1, 34 weeks" as the patient line, a green ECG trace that draws itself once when Home opens (skipped when Reduce motion is on), and three readings on the right in monitor style: HR 98 (green), BP 168/112 (amber, because she is pre-eclamptic), SpO2 97% (cyan). It tells the student at a glance what this app is about and who they are about to care for. Everything else on the page is quiet and disciplined.

Other screens borrow from real ward paperwork instead of generic cards:
- The study path on Home reads like a nursing checklist: a tick box per task, and the completion time written beside each finished task (like initials and time on a medication chart).
- My Results reads like a lab report: one row per test with result, reference (pass mark) and a flag when below it.
- The dose calculator reads like a prescription and calculation sheet: the order at the top, the working underneath.
- Settings is a plain grouped list, like a phone's own settings. No decoration.

## Home layout: a study path

The research team wants a fixed order, and the order really is a sequence, so Home shows it as a numbered path, not a grid of equal tiles:

```
[≡ title row: MgSO4 AR Sim                     (?) (gear)]
[ header: title, one-line subtitle, ECG trace          ]
[ participant: ID, group                        Edit   ]
 1  Learn                    10 topics          (done ✓)
 2  Dose calculations        practice 10        (next →)
 3  Knowledge test           pre-test / post-test
 4  AR clinical simulation   30 steps
 5  My results
```
Each row: number in a circle (green with a check when done), title, one-line description, and a status on the right ("Done", "Start here", "Continue"). Tapping any row opens it; the order is a recommendation, not a lock. "How to use" (?) and "Settings" (gear) sit in the top bar.

## Motion

Only motion that answers a touch: page slides, press ripple, sheet drag. One orchestrated moment: the ECG draw on Home. Reduce motion turns off the ECG draw and shortens page slides. No flashing or pulsing panels: alerts change color once with a short fade and then stay still.

## Writing

Plain, specific, active. Buttons say exactly what happens ("Check answer", "Next step", "Replay step", "Export results"). Empty states tell the student what to do next. Errors say what went wrong and how to fix it, without apologizing. No dashes as connectors, no "not X but Y", no inflated words (crucial, key, robust, seamless), no exclamation marks except real alerts. Clinical text stays exact: doses, thresholds and timings are never changed.
