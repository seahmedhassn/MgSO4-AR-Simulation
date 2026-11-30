#if MGSO4_READY
using System.Collections.Generic;

namespace MgSO4AR
{
    /// <summary>
    /// Study guide hints for the AR scenario: for each step, the principle behind it, taken from the
    /// step's Rationale and its Learn topic, written so that it does not name the correct option, number
    /// or order. Topic is the index of the related Learn topic (ClinicalContent.Cards), shown under the
    /// hint, or -1 where the topic title would give the answer away. Steps without an entry (the case
    /// briefing) have no hint button. Arabic: Resources/Localization/guide.json.
    ///
    /// The research team should review these texts like the rest of the clinical content.
    /// Used by ARSimController (hint button) and StudyGuide (topic links of the scenario passages).
    /// </summary>
    public static class StepHints
    {
        public class Hint
        {
            public readonly string Text; public readonly int Topic;
            public Hint(string text, int topic) { Text = text; Topic = topic; }
        }

        static readonly Dictionary<string, Hint> map = new Dictionary<string, Hint>
        {
            ["S01"] = new Hint("During a seizure, the mother's safety comes first: her airway, her breathing and protection from injury. Medicines come after that.", 0),
            ["S02"] = new Hint("Look for the drug that prevents further seizures. Lowering the blood pressure is a separate treatment.", -1),
            ["S03"] = new Hint("Think about what must be ruled out before any drug is given, and which bedside signs you will keep checking during therapy. Some tests are needed only in special cases.", 5),
            ["S04"] = new Hint("Follow the numbered list in the panel. The objects you still need to tap glow yellow.", 5),
            ["S04a"] = new Hint("Think about which route the loading dose needs, and what else may have to go in quickly later.", 3),
            ["S04b"] = new Hint("Gloves do not replace hand hygiene. Choose a method that really cleans the hands.", 4),
            ["S05"] = new Hint("A 50% solution has 50 g in 100 mL. Work out how many grams are in 1 mL, then divide the dose you need by that.", 4),
            ["S06"] = new Hint("A 20% solution has 20 g in 100 mL. First find the total volume that holds the dose, then take away the volume of MgSO4 50% already in the syringe.", 4),
            ["S07"] = new Hint("Do the taps in the order listed in the panel. A tap out of order is not counted.", 4),
            ["S08"] = new Hint("Think about what a fast injection of magnesium can do to breathing, blood pressure and heart rhythm.", 3),
            ["S09"] = new Hint("Recall the Pritchard regimen in Learn: how the IM part is split between the two sides, and what makes a deep IM injection of MgSO4 less painful.", 3),
            ["S10"] = new Hint("Do the taps in the order listed in the panel.", 3),
            ["S10a"] = new Hint("A large IM volume is shared between two sites. Think about how deep a magnesium injection must go.", 3),
            ["S10b"] = new Hint("Think about what keeps you and the next person safe from needle-stick injury and from used equipment.", -1),
            ["S11"] = new Hint("Decide whether you need the same drug or a different one, and whether the whole loading dose is needed again. Learn lists what to do when convulsions come back.", 3),
            ["S12"] = new Hint("Find the concentration of the bag first, in grams per mL. Then divide the dose per hour by that concentration to get mL per hour.", 8),
            ["S12a"] = new Hint("Recall the maintenance part of the Pritchard regimen: the dose, how often it is given and why the injection site changes.", 3),
            ["S13"] = new Hint("The risk of seizures does not end with the birth. MgSO4 is not an antihypertensive, so blood pressure does not decide how long it runs.", 3),
            ["S13a"] = new Hint("A reflex shows best when the leg is relaxed and the tendon is struck directly. Think about where the patellar tendon is.", 5),
            ["S13b"] = new Hint("Do the checks listed in the panel. Each object glows yellow until you tap it.", 5),
            ["S13c"] = new Hint("Compare each reading with its safe limit in Learn: respiratory rate, patellar reflexes and urine output. Only a reading outside its limit is a reason to withhold.", 5),
            ["S14"] = new Hint("Tap each glowing object and note what it shows. You will need these findings in the next step.", 5),
            ["S15"] = new Hint("Compare the findings with the table of serum levels and signs in Learn. Think about what a low urine output does to the magnesium level.", 6),
            ["S16"] = new Hint("Recall the standing orders for suspected toxicity: what stops more magnesium going in, what supports breathing, what reverses the effect and who you call.", 7),
            ["S17"] = new Hint("Tap the three objects named in the panel, in any order.", 7),
            ["S18"] = new Hint("Calcium given too fast causes low blood pressure and a slow heart rate. Think about the strength, the route and the speed.", 7),
            ["S18a"] = new Hint("When breathing stops, it has to be supported at once while help comes. Then think about what reverses the effect of magnesium and how it is given.", 7),
            ["S19"] = new Hint("Learn lists the signs from the lowest to the highest serum level. The first sign is the one that appears at the lowest level.", 6),
            ["S20"] = new Hint("Think of the bedside signs you check every hour and the safe limit of each one.", 5),
            ["S21"] = new Hint("A good SBAR call states the problem, your assessment, what you have already done and a specific request.", 8),
        };

        /// <summary>The hint of a step, or null when the step has none.</summary>
        public static Hint For(string stepId) =>
            stepId != null && map.TryGetValue(stepId, out var h) ? h : null;

        /// <summary>Related Learn topic of a step, or -1.</summary>
        public static int TopicFor(string stepId) => For(stepId)?.Topic ?? -1;
    }
}
#endif
