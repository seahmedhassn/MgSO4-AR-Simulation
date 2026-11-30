#if MGSO4_READY
namespace MgSO4AR
{
    public enum StepKind { Info, Single, Multi, Numeric, Tap, Pump }

    public class ScenarioStep
    {
        public string Id, Phase, Title, Narrative, Rationale, Source;
        public StepKind Kind;
        public string[] Options;
        public int[] Correct;
        public float Answer, Tolerance = 0.05f;
        public string Unit;
        public string[] Targets;
        public bool Ordered;
        public Vitals? Vitals;
        public string OnEnter;
        public float Points = 10f;
    }

    /// <summary>
    /// Clinical scenario "Mrs. Amal": eclampsia -> IV access and hand hygiene -> MgSO4 loading (IV + IM)
    /// -> decontamination -> maintenance (IV pump; IM regimen as alternative) -> hourly monitoring
    /// -> toxicity -> antidote -> respiratory arrest -> debrief. Phases follow Tanner's clinical-judgment model
    /// (Noticing, Interpreting, Responding, Reflecting) to support the Clinical Reasoning outcome.
    ///
    /// Step order matters: indices 0-4 (S00-S04) are used by DemoRecorder/AutoShot and must stay first.
    /// The step Id "S10" is checked by ARSimController (IM syringe fill), so do not rename it.
    /// Checklist coverage: Docs/checklist_mapping.md. Arabic: Resources/Localization/scenario.json.
    /// </summary>
    public static class ScenarioData
    {
        public const string Noticing = "Noticing", Interpreting = "Interpreting", Responding = "Responding", Reflecting = "Reflecting", Briefing = "Briefing";

        static Vitals V(float hr, float sys, float dia, float rr, float spo2, float urine, int reflex, float mg, string loc, float flush = 0)
            => MgSO4AR.Vitals.Make(hr, sys, dia, rr, spo2, urine, reflex, mg, loc, flush);

        public static ScenarioStep[] Build() => new[]
        {
            // 0
            new ScenarioStep {
                Id = "S00", Phase = Briefing, Kind = StepKind.Info, Points = 0, Title = "Case briefing",
                Narrative = "<b>Mrs. Amal</b> is 24 years old, G2 P1 and <b>34 weeks</b> pregnant. She has been admitted to the labour ward with <b>severe pre-eclampsia</b>.\n\n" +
                            "• BP 168/112 mmHg  • Proteinuria 3+\n• Severe headache, blurred vision and epigastric pain\n• Foley catheter in place\n\n" +
                            "You are her nurse. Look around the bedside: the monitor, the IV pole with the infusion pump, the medication tray and the urine bag. Tap an object in the scene to interact with it.",
                Vitals = V(98, 168, 112, 20, 97, 50, 3, 2.0f, "Alert"), OnEnter = "reset" },

            // 1
            new ScenarioStep {
                Id = "S01", Phase = Responding, Kind = StepKind.Single, Title = "Eclamptic seizure",
                Narrative = "Mrs. Amal suddenly has a <b>generalized tonic-clonic seizure</b>. What is your first priority?",
                Options = new[] {
                    "Call for help, turn her onto her left side, protect her from injury, keep the airway clear and give oxygen",
                    "Hold her arms and legs down firmly to stop the movements",
                    "Put a padded tongue blade between her teeth",
                    "Leave the bedside to fetch the doctor" },
                Correct = new[] { 0 },
                Rationale = "Stay with her. Shout for help and turn her onto her left side to protect the airway and lower the risk of aspiration. Prevent injury with padded rails and give oxygen. Do not restrain her and do not force anything into her mouth. The anticonvulsant comes next.",
                Source = ClinicalContent.S1 + "; " + ClinicalContent.S2,
                Vitals = V(128, 172, 114, 24, 91, 50, 3, 2.0f, "Seizing"), OnEnter = "seizure_on" },

            // 2
            new ScenarioStep {
                Id = "S02", Phase = Interpreting, Kind = StepKind.Single, Title = "Drug of choice",
                Narrative = "The seizure stopped after about 60 seconds. Mrs. Amal is post-ictal and drowsy. Which drug is the anticonvulsant of choice for preventing further seizures?",
                Options = new[] { "Diazepam IV", "Magnesium sulfate (MgSO4)", "Phenytoin IV", "Labetalol IV" },
                Correct = new[] { 1 },
                Rationale = "MgSO4 prevents recurrent seizures better than diazepam, phenytoin or the lytic cocktail (Cochrane 2010: RR 0.08 vs phenytoin), and it does not cause CNS depression in the mother or the newborn. MgSO4 is not an antihypertensive. BP is treated separately, with hydralazine or labetalol when the diastolic pressure is 110 mmHg or higher.",
                Source = ClinicalContent.S1 + "; " + ClinicalContent.S3,
                Vitals = V(108, 166, 110, 20, 96, 50, 3, 2.0f, "Post-ictal, drowsy"), OnEnter = "seizure_off" },

            // 3
            new ScenarioStep {
                Id = "S03", Phase = Noticing, Kind = StepKind.Multi, Title = "Safety checks before MgSO4",
                Narrative = "Which checks do you need before the first dose? Select all that apply, then press Submit.",
                Options = new[] {
                    "Confirm there is no contraindication (myasthenia gravis, heart block, myocardial damage, severe renal failure)",
                    "Record a baseline respiratory rate (it should be 16/min or more)",
                    "Check that the patellar reflexes are present",
                    "Measure hourly urine output from the Foley catheter (30 mL/h or more)",
                    "Ask a second qualified nurse to check the order, dose and pump set-up independently",
                    "Wait for a serum magnesium result before giving the loading dose",
                    "Stop all antihypertensive medication" },
                Correct = new[] { 0, 1, 2, 3, 4 },
                Rationale = "Confirm the indication and rule out contraindications, then assess respiratory rate, reflexes and urine output. An independent double check is needed every time a bag is hung or a rate is changed. Serum magnesium is not needed routinely before treatment. It is measured when there is renal impairment or the reflexes are absent.",
                Source = ClinicalContent.S4 + "; " + ClinicalContent.S2 },

            // 4
            new ScenarioStep {
                Id = "S04", Phase = Noticing, Kind = StepKind.Tap, Title = "Baseline assessment",
                Narrative = "Do the baseline assessment in the scene:\n1. Tap the right <b>knee</b> to test the patellar reflex (hand under the knee, then tap the tendon just below the kneecap).\n2. Tap the <b>chest</b> to count respirations for 1 full minute.\n3. Tap the <b>urine bag</b> to read the hourly output.",
                Targets = new[] { "knee", "chest", "urine" },
                Rationale = "Baseline findings: brisk reflexes (3+, typical of severe pre-eclampsia), RR 20/min and urine 50 mL/h. It is safe to start MgSO4. You will recheck these three signs every hour.",
                Source = ClinicalContent.S2 },

            // 5 (new)
            new ScenarioStep {
                Id = "S04a", Phase = Responding, Kind = StepKind.Single, Title = "Establish IV access",
                Narrative = "Before you prepare the loading dose, Mrs. Amal needs a working IV line. What do you set up?",
                Options = new[] {
                    "An IV cannula with a line of normal saline or Ringer's lactate",
                    "Nothing yet; insert a cannula only if she has a second seizure",
                    "A direct needle stick into a vein for each dose, without a cannula",
                    "A cannula, but only after the serum magnesium result is back" },
                Correct = new[] { 0 },
                Rationale = "The loading dose starts with an IV line of normal saline or Ringer's lactate. The IV dose goes in through this line, and the line stays in place for the maintenance infusion and for calcium gluconate if toxicity develops.",
                Source = ClinicalContent.S2 },

            // 6 (new)
            new ScenarioStep {
                Id = "S04b", Phase = Responding, Kind = StepKind.Single, Title = "Hand hygiene",
                Narrative = "You are about to prepare the 20% solution. How do you clean your hands first?",
                Options = new[] {
                    "Wash them thoroughly with soap and water, or use an alcohol hand rub and let them air dry",
                    "Put on gloves instead, because gloves replace hand hygiene",
                    "Wipe them on a clean towel",
                    "Rinse them with water only, as long as they look clean" },
                Correct = new[] { 0 },
                Rationale = "Preparation starts with hand hygiene: wash thoroughly with soap and water, or use an alcohol hand rub and let your hands air dry. Gloves do not replace hand hygiene.",
                Source = ClinicalContent.S2 },

            // 7
            new ScenarioStep {
                Id = "S05", Phase = Responding, Kind = StepKind.Numeric, Title = "Calculate the IV loading dose",
                Narrative = "Order: <b>4 g MgSO4 IV as a 20% solution</b>.\nAvailable: <b>MgSO4 50% vials (1 g in 2 mL)</b>.\n\nHow many mL of MgSO4 50% do you need for 4 g?",
                Answer = 8, Unit = "mL",
                Rationale = "50% means 50 g in 100 mL, which is 0.5 g/mL. 4 g / 0.5 g/mL = 8 mL. If your vials have a different concentration, recalculate so that you still mix exactly 4 g.",
                Source = ClinicalContent.S2 },

            // 8
            new ScenarioStep {
                Id = "S06", Phase = Responding, Kind = StepKind.Numeric, Title = "Dilute to 20%",
                Narrative = "4 g at 20% needs a total volume of 20 mL.\nHow many mL of <b>sterile water</b> do you add to the 8 mL of MgSO4 50%?",
                Answer = 12, Unit = "mL",
                Rationale = "20% is 0.2 g/mL, so 4 g / 0.2 g/mL = 20 mL in total. 20 mL minus 8 mL leaves 12 mL of sterile water.",
                Source = ClinicalContent.S2 + "; " + ClinicalContent.S3 },

            // 9
            new ScenarioStep {
                Id = "S07", Phase = Responding, Kind = StepKind.Tap, Ordered = true, Title = "Prepare the 20% solution",
                Narrative = "Your hands are clean. Prepare the syringe <b>in this order</b>:\n1. Tap the <b>water for injection</b> and draw 12 mL into the 20 mL syringe.\n2. Tap the <b>MgSO4 50% vials</b> and add 8 mL.\n3. Tap the <b>syringe</b> to label it 'MgSO4 4 g / 20 mL (20%)'.",
                Targets = new[] { "water", "mgso4", "syringe" },
                Rationale = "You drew 12 mL of sterile water and added 8 mL of MgSO4 50%, which gives 20 mL of 20% solution (4 g). Label the syringe clearly. Doses prepared on the unit carry a higher risk of error, so use premixed or pharmacy-prepared bags when they are available.",
                Source = ClinicalContent.S2 + "; " + ClinicalContent.S4, OnEnter = "syringe_empty" },

            // 10
            new ScenarioStep {
                Id = "S08", Phase = Responding, Kind = StepKind.Single, Title = "Give the IV loading dose",
                Narrative = "How do you give the 4 g loading dose (20 mL of 20%)?",
                Options = new[] {
                    "IV push as fast as possible (within 1 minute)",
                    "Slowly IV over 5-20 minutes, with the nurse staying at the bedside",
                    "Add it to a 1 L bag and run it by gravity without a pump",
                    "Deep IM into one buttock" },
                Correct = new[] { 1 },
                Rationale = "Give it slowly IV over 5-20 minutes (ACOG: 4-6 g over 20-30 minutes by infusion pump). A fast injection can cause respiratory depression, hypotension and arrhythmia. Stay at the bedside while the loading dose goes in. Warmth and flushing are common and expected.",
                Source = ClinicalContent.S2 + "; " + ClinicalContent.S1 + "; " + ClinicalContent.S4,
                Vitals = V(100, 160, 106, 18, 97, 48, 2, 5.5f, "Drowsy but rousable", 0.4f) },

            // 11
            new ScenarioStep {
                Id = "S09", Phase = Responding, Kind = StepKind.Single, Title = "IM part of the loading dose",
                Narrative = "In the WHO IV/IM (Pritchard) regimen, the IV dose is followed straight away by an IM dose. What is the IM dose?",
                Options = new[] {
                    "5 g (10 mL of 50%) deep IM into each buttock (10 g in total), each with 1 mL of 2% lignocaine",
                    "2 g IM into one buttock without anaesthetic",
                    "10 g IM into one buttock",
                    "No IM dose is needed" },
                Correct = new[] { 0 },
                Rationale = "The total loading dose is 4 g IV plus 10 g IM. Take two 20 mL syringes, draw 5 g (10 mL of 50%) into each, add 1 mL of 2% lignocaine to each and inject one deep IM into each buttock. The MaMoni chart uses 3 g per buttock, so always follow your national protocol.",
                Source = ClinicalContent.S2 + "; " + ClinicalContent.S3 },

            // 12 (Id "S10" is checked by ARSimController)
            new ScenarioStep {
                Id = "S10", Phase = Responding, Kind = StepKind.Tap, Ordered = true, Title = "Prepare one IM syringe",
                Narrative = "Prepare the first IM syringe <b>in this order</b>:\n1. Tap the <b>MgSO4 50% vials</b> and draw 10 mL (5 g).\n2. Tap <b>lignocaine 2%</b> and add 1 mL.",
                Targets = new[] { "mgso4", "lignocaine" },
                Rationale = "This syringe holds 5 g of MgSO4 with 1 mL of 2% lignocaine. Prepare the second syringe the same way for the other buttock.",
                Source = ClinicalContent.S2, OnEnter = "syringe_empty" },

            // 13 (new)
            new ScenarioStep {
                Id = "S10a", Phase = Responding, Kind = StepKind.Single, Title = "Give the IM injections",
                Narrative = "Both IM syringes are ready. Each holds 5 g of MgSO4 50% with 1 mL of 2% lignocaine. How do you give them?",
                Options = new[] {
                    "By deep IM injection: the first syringe into one buttock and the second into the other buttock",
                    "Both syringes into the same buttock",
                    "Just under the skin of the thigh",
                    "Into the IV line as a second bolus" },
                Correct = new[] { 0 },
                Rationale = "Give each 5 g dose by deep IM injection, one into each buttock, so she receives 10 g IM in total. With the 4 g IV, that completes the loading dose.",
                Source = ClinicalContent.S2 },

            // 14 (new)
            new ScenarioStep {
                Id = "S10b", Phase = Responding, Kind = StepKind.Multi, Title = "Decontaminate and dispose",
                Narrative = "The injections are done. Which steps complete the procedure? Select all that apply, then press Submit.",
                Options = new[] {
                    "Flush the needle and syringe with 0.5% chlorine solution three times",
                    "Put the needle and syringe in a puncture-proof container",
                    "Remove your gloves and discard them in a leakproof container or plastic bag",
                    "Wash your hands thoroughly with soap and water",
                    "Recap the needle before throwing it away",
                    "Keep the used syringe on the tray for the next dose" },
                Correct = new[] { 0, 1, 2, 3 },
                Rationale = "The loading dose ends with decontamination. Flush the needle and syringe with 0.5% chlorine solution three times and place them in a puncture-proof container. Discard your gloves in a leakproof container or plastic bag, then wash your hands with soap and water. Do not recap or reuse used needles and syringes.",
                Source = ClinicalContent.S2 },

            // 15
            new ScenarioStep {
                Id = "S11", Phase = Responding, Kind = StepKind.Single, Title = "Recurrent convulsion",
                Narrative = "15 minutes after the loading dose, Mrs. Amal has <b>another convulsion</b>. What do you give?",
                Options = new[] {
                    "2 g MgSO4 20% (10 mL) IV over 5 minutes",
                    "The full 14 g loading dose again",
                    "Diazepam 10 mg IV push",
                    "Nothing; wait for the next maintenance dose" },
                Correct = new[] { 0 },
                Rationale = "If convulsions recur after 15 minutes, give 2 g of MgSO4 20% IV over 5 minutes (ACOG: 2-4 g over 5 minutes). Refractory seizures need ICU care, other drugs such as sodium amobarbital or phenytoin, and neuroimaging.",
                Source = ClinicalContent.S2 + "; " + ClinicalContent.S1, OnEnter = "seizure_brief" },

            // 16
            new ScenarioStep {
                Id = "S12", Phase = Responding, Kind = StepKind.Pump, Title = "Program the maintenance infusion",
                Narrative = "Your unit uses the IV maintenance regimen. Pharmacy has sent a premixed bag of <b>MgSO4 20 g in 500 mL</b>. The order is <b>1 g per hour</b>.\n\nCalculate the rate, set the pump in mL/h and press START.",
                Answer = 25, Unit = "mL/h",
                Rationale = "The concentration is 20 g / 500 mL = 0.04 g/mL, so the rate is 1 g/h / 0.04 g/mL = 25 mL/h. A second nurse traces the line from bag to pump to patient and checks the rate. Use a smart pump with dose limits, and never give a bolus by turning up the maintenance rate by hand.",
                Source = ClinicalContent.S4 + "; " + ClinicalContent.S1 + "; " + ClinicalContent.S3, OnEnter = "pump_reset",
                Vitals = V(94, 154, 102, 18, 97, 45, 2, 6.0f, "Drowsy but rousable", 0.4f) },

            // 17 (new)
            new ScenarioStep {
                Id = "S12a", Phase = Responding, Kind = StepKind.Single, Title = "IM maintenance regimen",
                Narrative = "Some units use an IM maintenance regimen instead, for example when IV access is limited. If Mrs. Amal were on that regimen, what would she receive?",
                Options = new[] {
                    "5 g of MgSO4 50% with 1 mL of 2% lignocaine in the same syringe, deep IM into alternate buttocks every 4 hours",
                    "5 g of MgSO4 50% deep IM into the same buttock every hour",
                    "10 g of MgSO4 50% deep IM every 12 hours",
                    "2 g of MgSO4 50% IV push every 4 hours" },
                Correct = new[] { 0 },
                Rationale = "Each IM maintenance dose is 5 g of MgSO4 50% with 1 mL of 2% lignocaine in the same syringe, given by deep IM injection into alternate buttocks every 4 hours. Before each dose, check that RR is at least 16/min, the patellar reflexes are present and urine output has been at least 30 mL/h over the last 4 hours.",
                Source = ClinicalContent.S2 + "; " + ClinicalContent.S1 },

            // 18
            new ScenarioStep {
                Id = "S13", Phase = Reflecting, Kind = StepKind.Single, Title = "How long to continue?",
                Narrative = "How long should MgSO4 be continued?",
                Options = new[] {
                    "Until the blood pressure is normal",
                    "For 24 hours after delivery or the last convulsion, whichever is later",
                    "For 6 hours only",
                    "Until the next morning round" },
                Correct = new[] { 1 },
                Rationale = "Continue for 24 hours after delivery or after the last convulsion, whichever comes later. For a caesarean section, start it before surgery and continue for 24 hours postpartum. Stopping it early to prevent uterine atony is not recommended.",
                Source = ClinicalContent.S1 + "; " + ClinicalContent.S3 },

            // 19 (new)
            new ScenarioStep {
                Id = "S13a", Phase = Noticing, Kind = StepKind.Single, Title = "Testing the patellar reflex",
                Narrative = "The first hourly check is due. How do you test the patellar reflex?",
                Options = new[] {
                    "Place one hand under her knee, lift the leg off the bed and tap the patellar tendon just below the kneecap with a reflex hammer",
                    "Tap the middle of the kneecap while her leg lies flat on the bed",
                    "Ask her to kick her leg out straight",
                    "Tap the Achilles tendon at the ankle" },
                Correct = new[] { 0 },
                Rationale = "Support the knee off the bed with one hand and tap the tendon just below the kneecap with the reflex hammer. Check the reflexes every hour while MgSO4 is running, because losing the patellar reflex is the earliest sign of a rising magnesium level.",
                Source = ClinicalContent.S2 + "; " + ClinicalContent.S4 },

            // 20 (new)
            new ScenarioStep {
                Id = "S13b", Phase = Noticing, Kind = StepKind.Tap, Title = "1 hour later: hourly check",
                Narrative = "<b>One hour has passed.</b> Do the hourly check:\n1. Tap the <b>reflex hammer</b>, then the <b>knee</b>, to test the patellar reflex.\n2. Tap the <b>chest</b> and count respirations for 1 full minute.\n3. Tap the <b>urine bag</b> to read the output for the last hour.",
                Targets = new[] { "hammer", "knee", "chest", "urine" },
                Rationale = "Findings: patellar reflex present (2+), RR 18/min and urine 45 mL in the last hour. All three are within the safe limits: RR 16/min or more, reflexes present and urine 30 mL/h or more. Repeat this check every hour while MgSO4 is running.",
                Source = ClinicalContent.S2,
                Vitals = V(92, 150, 100, 18, 97, 45, 2, 6.0f, "Drowsy but rousable", 0.4f) },

            // 21 (new)
            new ScenarioStep {
                Id = "S13c", Phase = Interpreting, Kind = StepKind.Single, Title = "Continue or withhold?",
                Narrative = "RR 18/min, patellar reflex 2+, urine 45 mL in the last hour. What do you do with the maintenance infusion?",
                Options = new[] {
                    "Continue at 25 mL/h and repeat the checks in 1 hour",
                    "Stop the infusion because the reflex is weaker than at baseline",
                    "Increase the rate because she is still drowsy",
                    "Stop the hourly checks now that the infusion is running" },
                Correct = new[] { 0 },
                Rationale = "All three criteria are met, so MgSO4 continues. A 2+ reflex is still present; only an absent reflex is a reason to withhold. Withhold or delay MgSO4 if RR falls below 16/min, the patellar reflexes are absent, or urine output falls below 30 mL/h over the preceding 4 hours.",
                Source = ClinicalContent.S2 },

            // 22
            new ScenarioStep {
                Id = "S14", Phase = Noticing, Kind = StepKind.Tap, Title = "4 hours later: hourly check",
                Narrative = "<b>It is now 4 hours after the loading dose.</b> At your hourly check, Mrs. Amal is very drowsy and her face is flushed.\nReassess her: tap the <b>knee</b>, the <b>chest</b> (1 minute), the <b>urine bag</b> and the <b>monitor</b>.",
                Targets = new[] { "knee", "chest", "urine", "monitor" },
                Rationale = "Findings: patellar reflex absent, RR 10/min, urine 18 mL/h, SpO2 91%, somnolent.",
                Source = ClinicalContent.S2,
                Vitals = V(64, 142, 94, 10, 91, 18, 0, 11.5f, "Somnolent", 1f), OnEnter = "timeskip" },

            // 23
            new ScenarioStep {
                Id = "S15", Phase = Interpreting, Kind = StepKind.Single, Title = "Interpret the findings",
                Narrative = "Absent patellar reflex, RR 10/min, urine 18 mL/h, SpO2 91%, somnolent and flushed. What is happening?",
                Options = new[] {
                    "Expected therapeutic effect of MgSO4; continue",
                    "Magnesium sulfate toxicity",
                    "Worsening pre-eclampsia; increase the dose",
                    "Normal post-ictal state" },
                Correct = new[] { 1 },
                Rationale = "Loss of the patellar reflexes (about 8-12 mg/dL) and respiratory depression (12-16 mg/dL) are signs of toxicity. Oliguria (below 30 mL/h) slows magnesium excretion and raises the serum level. The therapeutic range is narrow: 5-9 mg/dL (4-7 mEq/L).",
                Source = ClinicalContent.S4 + "; " + ClinicalContent.S1 },

            // 24
            new ScenarioStep {
                Id = "S16", Phase = Responding, Kind = StepKind.Multi, Title = "Immediate nursing actions",
                Narrative = "Which actions do you take now? Select all that apply, then press Submit.",
                Options = new[] {
                    "Stop the MgSO4 infusion",
                    "Call for help and notify the provider (rapid response)",
                    "Give oxygen by face mask and monitor SpO2",
                    "Prepare and give calcium gluconate (the antidote)",
                    "Draw a STAT serum magnesium level",
                    "Give an extra 2 g MgSO4 bolus",
                    "Increase the infusion to 2 g/h",
                    "Give diazepam to sedate her" },
                Correct = new[] { 0, 1, 2, 3, 4 },
                Rationale = "Standing orders for suspected toxicity: stop the infusion, call for help, give oxygen and monitor RR and SpO2, draw a STAT magnesium level, and give calcium gluconate if breathing is depressed. If she stops breathing, ventilate with a bag-valve-mask and get advanced airway support.",
                Source = ClinicalContent.S4 + "; " + ClinicalContent.S1 },

            // 25
            new ScenarioStep {
                Id = "S17", Phase = Responding, Kind = StepKind.Tap, Title = "Act now",
                Narrative = "Tap the <b>infusion pump</b> to stop it, the <b>O2 mask</b> to give oxygen, and the <b>calcium gluconate</b> ampoule to prepare the antidote.",
                Targets = new[] { "pump", "o2", "cagluc" },
                Rationale = "The infusion is stopped, oxygen is on and the antidote is ready. Keep the calcium gluconate kit in the patient's room so it is always within reach.",
                Source = ClinicalContent.S4 },

            // 26
            new ScenarioStep {
                Id = "S18", Phase = Responding, Kind = StepKind.Single, Title = "Antidote dose",
                Narrative = "How do you give calcium gluconate?",
                Options = new[] {
                    "1 g = 10 mL of 10% calcium gluconate IV slowly over at least 3 minutes",
                    "10 g calcium gluconate IV push",
                    "1 g = 10 mL of 10% calcium gluconate IM",
                    "Calcium chloride 10 mL IV push in 10 seconds" },
                Correct = new[] { 0 },
                Rationale = "Give 10 mL of 10% calcium gluconate (1 g) IV slowly over at least 3 minutes to avoid hypotension and bradycardia. Calcium competes with magnesium at the neuromuscular junction, and its effect can wear off if the magnesium level stays high. Furosemide may increase magnesium excretion.",
                Source = ClinicalContent.S1 + "; " + ClinicalContent.S2 },

            // 27 (new)
            new ScenarioStep {
                Id = "S18a", Phase = Responding, Kind = StepKind.Single, Title = "If breathing stops",
                Narrative = "Suppose Mrs. Amal had stopped breathing (respiratory arrest). What would you do?",
                Options = new[] {
                    "Shout for help, ventilate her with a mask and bag, and give calcium gluconate 1 g (10 mL of 10%) IV slowly",
                    "Restart the MgSO4 infusion at a lower rate",
                    "Give calcium gluconate 1 g IV push and wait for her to breathe",
                    "Leave to find the doctor and start ventilation when help arrives" },
                Correct = new[] { 0 },
                Rationale = "In respiratory arrest, shout for help, assist ventilation with a mask and bag, and give calcium gluconate 1 g (10 mL of 10% solution) IV slowly. Intubation and assisted ventilation follow as needed.",
                Source = ClinicalContent.S2 + "; " + ClinicalContent.S1 },

            // 28
            new ScenarioStep {
                Id = "S19", Phase = Reflecting, Kind = StepKind.Single, Title = "Order of toxicity signs",
                Narrative = "After calcium gluconate and oxygen, her RR is 16/min and her reflexes are returning. Think back: as serum magnesium rises, which sign appears <b>first</b>?",
                Options = new[] { "Respiratory depression", "Cardiac arrest", "Loss of patellar reflexes", "Muscular paralysis" },
                Correct = new[] { 2 },
                Rationale = "The order is: loss of patellar reflexes (8-12 mg/dL), then warmth, flushing and somnolence (9-12), respiratory depression (12-16), muscular paralysis (15-17), altered cardiac conduction (above 18) and cardiac arrest (30-35). This is why reflexes are checked every hour.",
                Source = ClinicalContent.S4,
                Vitals = V(84, 146, 96, 16, 97, 35, 1, 7.5f, "Alert", 0.3f), OnEnter = "recovery" },

            // 29
            new ScenarioStep {
                Id = "S20", Phase = Reflecting, Kind = StepKind.Single, Title = "Criteria before the next dose",
                Narrative = "Which criteria must all be met before any repeat dose of MgSO4?",
                Options = new[] {
                    "RR 16/min or more, patellar reflexes present, urine 30 mL/h or more over the last 4 hours",
                    "RR 10/min or more and BP below 160/110 mmHg",
                    "SpO2 90% or more only",
                    "A serum Mg level drawn before every dose" },
                Correct = new[] { 0 },
                Rationale = "Withhold or delay the drug if RR is below 16/min, the patellar reflexes are absent, or urine output has been below 30 mL/h over the preceding 4 hours.",
                Source = ClinicalContent.S2 },

            // 30
            new ScenarioStep {
                Id = "S21", Phase = Reflecting, Kind = StepKind.Single, Title = "Communicate with SBAR",
                Narrative = "You phone the obstetrician. Which is the best SBAR <b>Assessment and Recommendation</b>?",
                Options = new[] {
                    "\"She seems a bit off. Can you come when you are free?\"",
                    "\"I think this is MgSO4 toxicity: reflexes absent, RR 10, urine 18 mL/h. I stopped the infusion and gave oxygen and calcium gluconate. Please come now and order a STAT Mg level.\"",
                    "\"The patient is fine now. I will continue the infusion as ordered.\"",
                    "\"I increased the rate because she is drowsy.\"" },
                Correct = new[] { 1 },
                Rationale = "Use SBAR and closed-loop communication to make the urgency clear: state the problem, your assessment, what you have done and a specific request. Anyone on the team can raise a concern ('I am concerned... this is a safety issue').",
                Source = ClinicalContent.S4 },
        };
    }
}
#endif
