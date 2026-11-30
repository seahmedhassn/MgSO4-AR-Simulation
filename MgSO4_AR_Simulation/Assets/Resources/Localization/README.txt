Translations for the app (English -> Arabic)

Every .json file in this folder is one flat UTF-8 object:

    { "English text": "Arabic text", ... }

The English text is the key. It must match the string in the code exactly
(the app also tries the trimmed text). Escapes: \" \\ \n \t \uXXXX.

How it is used
- Builds with the Unity Localization package (define L10N_PKG): before every build
  MgSO4Localization reads all files here into the String Table Collection "UI"
  (Assets/Localization/Tables): key = English, en = English, ar = Arabic,
  and logs a completeness check. At runtime L10n reads that table.
- Without the package the app reads these files directly from Resources.

Writing Arabic
- Modern Standard Arabic, plain and clinical.
- Keep abbreviations and units in English: MgSO4, IM, IV, mg/dL, mL, g, BP, SpO2.
- Western digits (0-9). Never change a dose, threshold or time.
- Keep rich-text tags (<b>, <i>, <color=...>, <size=...>) and {0} placeholders as they are.
- Write normal (logical) Arabic. The app joins the letters and orders the line right to left.

Files
- common.json: shared UI words and the strings of the UI toolkit (UIKit, widgets, splash).
- clinical.json: learning content and the simulation.
- guide.json: the Study guide page, its How to use entries and the scenario hints (Core/StudyGuide.cs, Core/StepHints.cs).
- Other agents/pages may add their own file; a key defined twice takes the later file (by name).
