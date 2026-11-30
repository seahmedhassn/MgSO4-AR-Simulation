# MgSO4 checklist to AR scenario mapping

Sources: `mgso4_checklist.docx` (Jhpiego 2017, "MgSO4 Dosing and Monitoring Checklist") and `eclampsia_and_mgso4.docx`.
Scenario: `Assets/Scripts/Sim/ScenarioData.cs` (31 steps, index 0-30). Arabic strings: `Assets/Resources/Localization/scenario.json`.

"Step" gives the step index and Id. "Change" says whether the item was already covered (existing), added as a new step (new step), or added to the text of an existing step (added text).

## Preparation of 4 g 20% solution

| Checklist item | Covered by step | Change |
|---|---|---|
| Wash hands with soap and water or use alcohol hand rub and air dry | 6 S04b Hand hygiene; 9 S07 narrative | New step. S07 previously only said "after hand hygiene". |
| Using a 20 mL syringe, draw 12 mL sterile water for injection | 8 S06 (calculation), 9 S07 (tap: water) | Existing |
| Add 8 mL MgSO4 50% to make 20 mL of 20% (4 g / 20 mL); vial contains 1 g / 2 mL | 7 S05, 8 S06, 9 S07 (tap: mgso4, syringe label) | Existing |
| If the concentration is different, correctly mix 4 g of MgSO4 | 7 S05 rationale | Added text |

## Administration of loading dose

| Checklist item | Covered by step | Change |
|---|---|---|
| Establish an IV line with normal saline or Ringer's lactate | 5 S04a Establish IV access | New step |
| Draw 4 g MgSO4 50% (8 mL) and add 12 mL sterile water or saline in the same syringe | 7 S05, 8 S06, 9 S07 | Existing. Disagreement: this section of the checklist draws MgSO4 first and allows water or saline; the preparation section (and the existing S07 tap order) draws water first and uses sterile water. Kept the existing step. |
| Give the 4 g 20% solution IV over 5-20 minutes | 10 S08 | Existing. S08 rationale also quotes ACOG (4-6 g over 20-30 minutes by pump); kept. |
| Using two 20 mL syringes, draw 5 g MgSO4 50% (10 mL) into each | 11 S09, 12 S10 (tap: mgso4) | Existing |
| Add 1 mL 2% lignocaine to each syringe | 11 S09, 12 S10 (tap: lignocaine) | Existing. S10 rationale now covers only the syringe; the disposal text moved to S10b. |
| Inject 1st syringe deep IM into one buttock (5 g) | 13 S10a Give the IM injections | New step |
| Inject 2nd syringe deep IM into the other buttock (5 g) | 13 S10a | New step |
| If convulsions recur after 15 minutes, give 2 g MgSO4 20% IV over 5 minutes | 15 S11 | Existing |
| Decontaminate: flush needle and syringe with 0.5% chlorine 3 times, then put in a puncture-proof container | 14 S10b Decontaminate and dispose | New step (was one line in the S10 rationale). Order note: the checklist lists decontamination after the recurrent-convulsion item; the scenario puts it straight after the IM injections, before the recurrent convulsion (S11). |
| Remove gloves and discard in a leakproof container or plastic bag | 14 S10b | New step |
| Wash hands thoroughly with soap and water | 14 S10b | New step |

## Monitoring for signs of toxicity

| Checklist item | Covered by step | Change |
|---|---|---|
| Count respiratory rate for 1 minute every hour; rate should be 16 or more | 3 S03, 4 S04, 20 S13b, 22 S14 | Existing (S03, S04, S14); new hourly check S13b |
| Patellar reflexes should be present; check every hour | 3 S03, 4 S04, 20 S13b, 22 S14 | Existing; new hourly check S13b |
| Place one hand under the knee and lift the leg off the bed | 4 S04 narrative, 19 S13a Testing the patellar reflex | New step S13a |
| Tap the patellar tendon just below the kneecap with a reflex hammer | 19 S13a, 20 S13b (tap: hammer, knee) | New steps. Uses the existing "hammer" tap target. |
| Indwelling urinary catheter; measure urine output hourly; 30 mL/h or more | 0 S00 (Foley in place), 3 S03, 4 S04, 20 S13b, 22 S14 | Existing; new hourly check S13b |

## Administration of maintenance dose

| Checklist item | Covered by step | Change |
|---|---|---|
| Before repeating MgSO4, check RR at least 16/min | 21 S13c, 29 S20, 17 S12a rationale | Existing (S20); new S13c |
| Before repeating, check patellar reflexes present | 21 S13c, 29 S20, 17 S12a rationale | Existing (S20); new S13c |
| Before repeating, check urine at least 30 mL/h over 4 hours | 21 S13c, 29 S20, 17 S12a rationale | Existing (S20); new S13c |
| Give 5 g MgSO4 50% with 1 mL 2% lignocaine in the same syringe, deep IM into alternate buttocks every 4 hours | 17 S12a IM maintenance regimen | New step. Disagreement: the existing scenario uses IV maintenance by pump (S12, 1 g/h, from the eclampsia document/ACOG). Kept S12 as the maintenance step for Mrs. Amal and added the checklist IM regimen as a knowledge question. |
| Withhold or delay if RR below 16/min | 21 S13c, 29 S20 | Existing (S20); new S13c |
| Withhold or delay if patellar reflexes absent | 21 S13c, 29 S20, 22-24 S14-S16 | Existing; new S13c |
| Withhold or delay if urine below 30 mL/h over the preceding 4 hours | 21 S13c, 29 S20 | Existing (S20); new S13c |
| Respiratory arrest: shout for help | 27 S18a If breathing stops | New step |
| Respiratory arrest: assist ventilation with mask and bag | 27 S18a; 24 S16 rationale | New step |
| Respiratory arrest: give calcium gluconate 1 g (10 mL of 10%) IV slowly | 27 S18a; 26 S18 | Existing (S18); new S18a. S18 says "over at least 3 minutes" (eclampsia document), which is consistent with "slowly". |

## Other differences kept as they are

| Item | Step | Note |
|---|---|---|
| IM loading dose per buttock | 11 S09 | Checklist: 5 g per buttock. S09 rationale also mentions the MaMoni chart (3 g); kept, with the instruction to follow the national protocol. |
| Items from the eclampsia document only (drug of choice, contraindications, duration 24 h postpartum, toxicity levels, antidote, SBAR) | 2, 3, 18, 22-26, 28, 30 | Not in the checklist; existing steps kept unchanged apart from wording. |

## Index changes

Steps 0-4 (S00-S04) keep their indices. New steps were inserted at 5, 6, 13, 14, 17, 19, 20, 21 and 27, so every original step from S05 onward moved:

| Id | Old index | New index |
|---|---|---|
| S05 | 5 | 7 |
| S06 | 6 | 8 |
| S07 | 7 | 9 |
| S08 | 8 | 10 |
| S09 | 9 | 11 |
| S10 | 10 | 12 |
| S11 | 11 | 15 |
| S12 | 12 | 16 |
| S13 | 13 | 18 |
| S14 | 14 | 22 |
| S15 | 15 | 23 |
| S16 | 16 | 24 |
| S17 | 17 | 25 |
| S18 | 18 | 26 |
| S19 | 19 | 28 |
| S20 | 20 | 29 |
| S21 | 21 | 30 |
