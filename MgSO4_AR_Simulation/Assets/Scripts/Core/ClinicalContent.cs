#if MGSO4_READY
namespace MgSO4AR
{
    public class LearnCard
    {
        public string Title, Body, Source;
        public LearnCard(string t, string b, string s) { Title = t; Body = b; Source = s; }
    }

    public class MCQ
    {
        public string Question;
        public string[] Options;
        public int Correct;
        public string Rationale;
        public string Topic;
        public MCQ(string topic, string q, string[] o, int c, string r) { Topic = topic; Question = q; Options = o; Correct = c; Rationale = r; }
    }

    /// <summary>
    /// Teaching content derived from the project documents:
    ///  [1] "Eclampsia and Role of Magnesium Sulfate" (ACOG-based notes)
    ///  [2] Jhpiego (2017) MgSO4 Dosing and Monitoring Checklist
    ///  [3] MaMoni MNCSP Flow Chart for Specific Management of Severe Pre-eclampsia and Eclampsia (WHO-based)
    ///  [4] AHRQ Safety Program for Perinatal Care - Safe Medication Administration: Magnesium Sulfate
    ///
    /// Localization: every string here is an English key in Resources/Localization/clinical.json.
    /// Title, Body, Rationale, Question, each Option, Topic and each S1-S4 constant are separate keys;
    /// a combined Source such as S1 + "; " + S4 is also a key. SourceLine() builds the translated
    /// "Source: ..." caption.
    /// </summary>
    public static class ClinicalContent
    {
        public const string S1 = "Eclampsia & MgSO4 notes (ACOG)";
        public const string S2 = "Jhpiego MgSO4 Dosing & Monitoring Checklist (2017)";
        public const string S3 = "MaMoni/WHO Flow Chart: Severe Pre-eclampsia & Eclampsia";
        public const string S4 = "AHRQ Safe Medication Administration: Magnesium Sulfate";

        /// <summary>Translated "Source: ..." caption (italic). Each "; "-separated source is translated on its own.</summary>
        public static string SourceLine(string source)
        {
            var parts = source.Split(new[] { "; " }, System.StringSplitOptions.None);
            for (int i = 0; i < parts.Length; i++) parts[i] = L10n.T(parts[i]);
            return string.Format(L10n.T("<i>Source: {0}</i>"), string.Join(L10n.T("; "), parts));
        }

        public static readonly LearnCard[] Cards =
        {
            new LearnCard("1. What is eclampsia?",
                "Eclampsia is new-onset convulsions (tonic-clonic, focal or multifocal) during pregnancy or postpartum in a woman with pre-eclampsia, when no other neurological disease explains them.\n\n" +
                "• It is a life-threatening emergency: the mother can become hypoxic, aspirate or die.\n" +
                "• Most women have warning signs first, such as severe headache, visual changes or epigastric pain.\n" +
                "• Some women do not show the classic signs of pre-eclampsia (hypertension, proteinuria).\n" +
                "• If seizures start 2-3 days postpartum, or occur while the woman is already on MgSO4, look for other cerebral causes.", S1),

            new LearnCard("2. Why magnesium sulfate?",
                "MgSO4 is the anticonvulsant of choice for preventing and treating eclamptic seizures.\n\n" +
                "• It prevents recurrent seizures better than diazepam, phenytoin or the 'lytic cocktail' (Cochrane 2010: RR 0.08 vs phenytoin).\n" +
                "• Compared with phenytoin, it leads to less pneumonia, mechanical ventilation and ICU admission.\n" +
                "• It does not cause CNS depression in the mother or the newborn. Diazepam and lorazepam can cause maternal apnoea.\n\n" +
                "<b>MgSO4 is not an antihypertensive.</b> Treat BP separately when diastolic BP is >= 110 mmHg (for example, with hydralazine or labetalol).", S1),

            new LearnCard("3. Indications and contraindications",
                "<b>Give MgSO4 to:</b>\n• All women with eclampsia\n• All women with pre-eclampsia with severe features\n• Other uses: fetal neuroprotection before 32 weeks, short-term tocolysis\n\n" +
                "<b>Contraindications (use another drug):</b>\n• Myasthenia gravis\n• Hypocalcaemia\n• Moderate to severe renal failure\n• Heart block, cardiac ischaemia, myocarditis or myocardial damage\n\n" +
                "Do not give it for longer than 5-7 days, because it can cause fetal bone demineralisation.", S1 + "; " + S4),

            new LearnCard("4. Dosing regimens",
                "<b>WHO IV/IM (Pritchard) regimen, Jhpiego checklist</b>\n• Loading: 4 g of 20% IV over 5-20 min, then 10 g IM (5 g of 50% deep IM in each buttock with 1 mL 2% lignocaine).\n• Maintenance: 5 g of 50% with 1 mL lignocaine deep IM every 4 h, alternating buttocks.\n• Convulsion recurs after 15 min: 2 g of 20% IV over 5 min.\n\n" +
                "<b>ACOG IV regimen</b>\n• Loading: 4-6 g IV by infusion pump over 20-30 min.\n• Maintenance: 1-2 g/h by continuous IV infusion.\n• Seizure recurs: 2-4 g IV over 5 min.\n\n" +
                "<b>MaMoni chart (Bangladesh/WHO)</b>\n• IV/IM: 4 g (8 mL) in 12 mL water, slow IV over 10-15 min, plus 3 g IM in each buttock; then 2.5 g IM every 4 hours.\n• IV only (Nalepsin 4 g/100 mL): 60-75 drops/min over 20 min, then 25 mL/h.\n\n" +
                "Continue for 24 hours after delivery or after the last convulsion, whichever is later. Follow your national or institutional protocol.", S1 + "; " + S2 + "; " + S3),

            new LearnCard("5. Preparing 4 g of 20% solution",
                "1. Wash your hands with soap and water or an alcohol rub.\n" +
                "2. Draw 12 mL of sterile water for injection into a 20 mL syringe.\n" +
                "3. Add 8 mL of MgSO4 50% (one vial = 1 g in 2 mL). This gives 4 g in 20 mL, a 20% solution.\n" +
                "4. Label the syringe clearly.\n\n" +
                "<b>Calculation:</b> 50% = 0.5 g/mL, so 4 g = 8 mL. 20% = 0.2 g/mL, so 4 g needs 20 mL in total; add 12 mL.\n\n" +
                "Doses prepared on the unit carry a higher risk of error. Use premixed or pharmacy-prepared bags (e.g., 4 g/100 mL bolus, 20 g/500 mL maintenance) when they are available.", S2 + "; " + S4),

            new LearnCard("6. Hourly monitoring",
                "Check every hour during therapy:\n" +
                "• Respiratory rate: count for 1 full minute. It must be >= 16/min.\n" +
                "• Patellar reflexes: they must be present. Put a hand under the knee, lift the leg and tap the tendon just below the kneecap.\n" +
                "• Urine output: use an indwelling catheter and measure it hourly. It must be >= 30 mL/h.\n" +
                "• Also check BP, pulse, SpO2, level of consciousness, fetal heart rate and signs of labour.\n\n" +
                "<b>Withhold or delay the next dose if:</b>\n• RR < 16/min\n• Patellar reflexes are absent\n• Urine output < 30 mL/h over the preceding 4 hours\n\n" +
                "A nurse should stay at the bedside during the loading dose.", S2 + "; " + S4),

            new LearnCard("7. Toxicity: levels and signs",
                "Serum Mg (mg/dL) and clinical signs:\n" +
                "• 1.7-2.4: normal adult\n• 5-9: therapeutic (4-7 mEq/L)\n• 8-12: loss of patellar reflexes\n• 9-12: warmth, flushing\n• 10-12: somnolence\n• 12-16: respiratory difficulty or depression\n• 15-17: muscular paralysis\n• > 18: altered cardiac conduction\n• 30-35: cardiac arrest\n\n" +
                "Most women do not need routine serum levels. Check them if the woman has renal dysfunction or absent reflexes. Agree on one unit (mg/dL, mEq/L or mmol/L) to avoid miscommunication.", S4 + "; " + S1),

            new LearnCard("8. Managing toxicity",
                "Standing orders when toxicity is suspected:\n" +
                "1. Call for help or activate the rapid response, and notify the provider.\n" +
                "2. Stop the magnesium infusion.\n" +
                "3. Give oxygen. Monitor RR, respiratory pattern and SpO2.\n" +
                "4. Draw a STAT serum magnesium level.\n" +
                "5. Give the antidote: <b>calcium gluconate 1 g (10 mL of 10%) IV slowly over at least 3 min</b>. A fast injection causes hypotension and bradycardia.\n" +
                "6. If respiratory arrest occurs: bag-valve-mask ventilation, calcium gluconate and advanced airway support.\n\n" +
                "The effect of calcium can wear off if the Mg level stays high. Furosemide may increase urinary excretion. Keep a calcium gluconate kit in the room.", S1 + "; " + S2 + "; " + S4),

            new LearnCard("9. Safety practices (AHRQ)",
                "• Follow standard criteria for use. Verify and document the indication and the absence of contraindications.\n" +
                "• Use premixed or pharmacy-prepared bags, not bags prepared on the unit.\n" +
                "• Use a calibrated (smart) infusion pump with free-flow protection and hard dose limits. Never give the bolus by manually raising the maintenance rate.\n" +
                "• 500 mL maintenance bags are easier to tell apart from 1 L fluid bags and limit accidental overdose.\n" +
                "• A second nurse does an independent double-check whenever a bag is hung or the rate changes, tracing the line from bag to pump to patient.\n" +
                "• Remove the line from the IV port when therapy stops.\n" +
                "• Use SBAR, call-outs and closed-loop communication. Anyone can 'stop the line'.", S4),

            new LearnCard("10. Delivery, refractory seizures and BP",
                "<b>Delivery:</b> aim to deliver within 6-8 h (WHO/MaMoni). After vaginal birth, continue the infusion for 24 h postpartum. For caesarean birth, start it before surgery and continue for 24 h postpartum. Do not stop it because of concern about uterine atony.\n\n" +
                "<b>Refractory seizures:</b> manage in the ICU. Consider sodium amobarbital 250 mg IV over 3 min, or phenytoin, and consider neuroimaging.\n\n" +
                "<b>IM-only option</b> (when IV access is limited): 10 g IM loading dose (5 g in each buttock with 1 mL 2% lignocaine), then 5 g every 4 h.\n\n" +
                "<b>BP control (diastolic >= 110 mmHg):</b> hydralazine 5-10 mg slow IV, repeated every 15 min, or labetalol 20 mg IV, then 40-80 mg every 15 min (max 300 mg), until diastolic BP is about 90 mmHg.", S1 + "; " + S3),
        };

        public static readonly MCQ[] Quiz =
        {
            new MCQ("Basics", "Eclampsia is best defined as:", new[] { "Severe hypertension in pregnancy", "New-onset seizures in a woman with pre-eclampsia, not explained by other causes", "Proteinuria with oedema", "Seizures only in women with known epilepsy" }, 1,
                "Eclampsia is new-onset tonic-clonic, focal or multifocal convulsions during pregnancy or postpartum that no other neurological pathology explains."),
            new MCQ("Basics", "Which drug is the anticonvulsant of choice for eclampsia?", new[] { "Diazepam", "Phenytoin", "Magnesium sulfate", "Labetalol" }, 2,
                "MgSO4 prevents recurrent seizures better than diazepam, phenytoin or the lytic cocktail."),
            new MCQ("Basics", "In pre-eclampsia, magnesium sulfate is used as:", new[] { "An antihypertensive", "An anticonvulsant (seizure prophylaxis)", "A diuretic", "A tocolytic only" }, 1,
                "MgSO4 is not an antihypertensive agent. BP is treated separately."),
            new MCQ("Indications", "Which is a contraindication to MgSO4?", new[] { "Gestational diabetes", "Myasthenia gravis", "Anaemia", "Previous caesarean section" }, 1,
                "Contraindications include myasthenia gravis, hypocalcaemia, moderate to severe renal failure, heart block, cardiac ischaemia and myocarditis."),
            new MCQ("Dose", "The WHO/Jhpiego IV loading dose of MgSO4 is:", new[] { "1 g of 20% IV over 1 min", "4 g of 20% IV over 5-20 minutes", "10 g IV push", "4 g of 50% undiluted IV push" }, 1,
                "Give 4 g of 20% solution IV slowly over 5-20 minutes. The Pritchard regimen adds 10 g IM."),
            new MCQ("Calculation", "MgSO4 50% vials contain 1 g in 2 mL. How many mL contain 4 g?", new[] { "4 mL", "8 mL", "10 mL", "16 mL" }, 1,
                "50% = 0.5 g/mL, so 4 g / 0.5 g/mL = 8 mL."),
            new MCQ("Calculation", "To make 4 g of a 20% solution from 8 mL of 50% MgSO4, you add:", new[] { "2 mL sterile water", "8 mL sterile water", "12 mL sterile water", "20 mL sterile water" }, 2,
                "20% = 0.2 g/mL, so 4 g needs 20 mL in total. 20 - 8 = 12 mL of sterile water."),
            new MCQ("Dose", "In the Pritchard IM regimen, each buttock receives:", new[] { "1 g MgSO4", "5 g of 50% (10 mL) + 1 mL 2% lignocaine", "10 g of 20%", "2 g of 50% without anaesthetic" }, 1,
                "Each buttock gets 5 g (10 mL of 50%) deep IM with 1 mL 2% lignocaine, 10 g in total."),
            new MCQ("Calculation", "A premixed bag holds 20 g MgSO4 in 500 mL. The order is 1 g/h. The pump rate is:", new[] { "10 mL/h", "20 mL/h", "25 mL/h", "50 mL/h" }, 2,
                "20 g / 500 mL = 0.04 g/mL, so 1 g/h / 0.04 g/mL = 25 mL/h."),
            new MCQ("Dose", "If convulsions recur 15 minutes after the loading dose, give:", new[] { "2 g of 20% MgSO4 IV over 5 minutes", "Repeat the whole 14 g loading dose", "Diazepam 10 mg IV push", "Nothing until the next maintenance dose" }, 0,
                "Give 2 g of MgSO4 20% IV over 5 minutes (ACOG: 2-4 g over 5 min)."),
            new MCQ("Monitoring", "Before each repeat dose, the respiratory rate must be at least:", new[] { "10/min", "12/min", "16/min", "24/min" }, 2,
                "Withhold the dose if RR falls below 16 per minute (Jhpiego checklist)."),
            new MCQ("Monitoring", "The minimum acceptable urine output during MgSO4 therapy is:", new[] { "10 mL/h", "30 mL/h", "60 mL/h", "100 mL/h" }, 1,
                "Urine output should be >= 30 mL/h because the kidneys excrete Mg."),
            new MCQ("Monitoring", "How should respirations be counted?", new[] { "15 seconds x 4", "For one full minute, every hour", "Only when the alarm sounds", "Once every 8 hours" }, 1,
                "Count the respiratory rate for 1 full minute every hour."),
            new MCQ("Toxicity", "The FIRST clinical sign of rising magnesium levels is usually:", new[] { "Cardiac arrest", "Loss of patellar reflexes", "Respiratory arrest", "Hypertension" }, 1,
                "Loss of patellar reflexes (8-12 mg/dL) comes before respiratory depression (12-16 mg/dL) and cardiac arrest (30-35 mg/dL)."),
            new MCQ("Toxicity", "The therapeutic serum magnesium range is:", new[] { "1.7-2.4 mg/dL", "5-9 mg/dL (4-7 mEq/L)", "12-16 mg/dL", "30-35 mg/dL" }, 1,
                "Keep the serum concentration at 5-9 mg/dL (4-7 mEq/L)."),
            new MCQ("Toxicity", "Respiratory depression typically occurs at a serum Mg of about:", new[] { "3 mg/dL", "7 mg/dL", "12-16 mg/dL", "40 mg/dL" }, 2,
                "Respiratory difficulty or depression occurs at 12-16 mg/dL (> 10 mEq/L)."),
            new MCQ("Antidote", "The antidote for magnesium toxicity is:", new[] { "Naloxone", "Calcium gluconate 10%", "Potassium chloride", "Sodium bicarbonate" }, 1,
                "Calcium competitively inhibits magnesium at the neuromuscular junction."),
            new MCQ("Antidote", "The correct calcium gluconate dose and route is:", new[] { "1 g (10 mL of 10%) IV slowly over >= 3 min", "10 g IV push", "1 g IM", "100 mL of 10% over 1 min" }, 0,
                "Give 10 mL of 10% calcium gluconate (1 g) IV slowly over at least 3 minutes to avoid hypotension and bradycardia."),
            new MCQ("Safety", "When a new MgSO4 bag is hung or the rate is changed, best practice is:", new[] { "Ask the patient to watch the pump", "Independent double-check by a second qualified nurse, tracing bag to pump to patient", "Double the rate briefly to prime the line", "Use any 1 L bag available" }, 1,
                "AHRQ recommends independent verification of the label, dose, tubing and pump set-up."),
            new MCQ("Duration", "MgSO4 is usually continued for:", new[] { "6 hours", "Until BP is normal", "24 hours after delivery or the last convulsion, whichever is later", "7 days" }, 2,
                "Continue for 24 hours after delivery or after the last convulsion."),
        };
    }
}
#endif
