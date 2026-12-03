#if MGSO4_READY
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>
    /// The vitals strip of the HUD: HR, BP, SpO2, RR, urine and reflex in coloured columns, with a live ECG
    /// line. Built again with the HUD (SimHud); the texts are only rewritten when a shown value changes.
    /// </summary>
    public class VitalsStrip
    {
        Text[] vitalVals;
        EcgGraphic stripEcg;
        int lastVitalsKey;
        Text[] lastVitalTexts;          // the strip of the current HUD (a rebuild makes new texts)

        /// <summary>Vitals monitor card: labelled columns with coloured values + live ECG.</summary>
        public void Build(RectTransform topChrome, Color glass)
        {
            var strip = UIKit.MakeImage(topChrome, glass, true, "Vitals");
            UIKit.Anchor(strip.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -268), new Vector2(-18, -130));
            var cols = UIKit.NewRect("Cols", strip.transform);
            UIKit.Stretch(cols, 14, 10, 14, 26);
            UIKit.HStack(cols, 4);
            string[] names = { "HR", "BP", "SpO2", "RR", "Urine", "Reflex" };
            Color[] colours = { Theme.VitalGreen, Theme.VitalRed, Theme.VitalCyan, Theme.VitalYellow, Color.white, Theme.VitalYellow };
            vitalVals = new Text[names.Length];
            for (int k = 0; k < names.Length; k++)
            {
                var c = UIKit.NewRect(names[k], cols);
                UIKit.VStack(c, 0, 0, TextAnchor.UpperCenter);
                UIKit.LE(c, -1, -1, -1, -1, k == 1 ? 1.5f : 1f);
                UIKit.MakeText(c, names[k], 21, new Color(1, 1, 1, 0.6f), FontStyle.Normal, TextAnchor.MiddleCenter);
                vitalVals[k] = UIKit.MakeText(c, "--", 38, colours[k], FontStyle.Bold, TextAnchor.MiddleCenter);
                vitalVals[k].horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            var ecgRt = UIKit.NewRect("ECG", strip.transform);
            UIKit.Anchor(ecgRt, new Vector2(0, 0), new Vector2(1, 0), new Vector2(20, 4), new Vector2(-20, 30));
            stripEcg = ecgRt.gameObject.AddComponent<EcgGraphic>();
            var ecgCol = Theme.VitalGreen; ecgCol.a = 0.8f;
            stripEcg.color = ecgCol; stripEcg.Thickness = 2.5f; stripEcg.raycastTarget = false;
        }

        /// <summary>ECG speed and flat line (LateUpdate).</summary>
        public void UpdateEcg(VitalsMonitor monitor)
        {
            if (stripEcg != null && monitor != null)
            {
                stripEcg.Bpm = Mathf.Max(30f, monitor.Current.hr);
                stripEcg.Flat = monitor.Target.hr <= 0.5f;
            }
        }

        /// <summary>Vitals strip. RR, urine and reflex show "?" in the scenario until the student assessed them.</summary>
        public void UpdateValues(VitalsMonitor monitor, bool explorer, HashSet<string> assessed)
        {
            var c = monitor.Current;
            bool alive = explorer || monitor.Target.hr > 0;
            int rf = monitor.Target.reflex;
            // the texts are rebuilt only when a shown value changes (no new strings every frame)
            int key = Hash(Mathf.RoundToInt(c.hr), Mathf.RoundToInt(c.sys), Mathf.RoundToInt(c.dia), Mathf.RoundToInt(c.spo2),
                Mathf.RoundToInt(c.rr), Mathf.RoundToInt(c.urine), rf,
                (alive ? 1 : 0) | (explorer ? 2 : 0) | (assessed.Contains("chest") ? 4 : 0) | (assessed.Contains("urine") ? 8 : 0) | (assessed.Contains("knee") ? 16 : 0));
            if (vitalVals == lastVitalTexts && key == lastVitalsKey) return;
            lastVitalTexts = vitalVals; lastVitalsKey = key;
            const string Q = "?";
            vitalVals[0].text = alive ? $"{c.hr:0}" : "--";
            vitalVals[1].text = alive ? $"{c.sys:0}/{c.dia:0}" : "--";
            vitalVals[2].text = alive ? $"{c.spo2:0}%" : "--";
            vitalVals[3].text = explorer || assessed.Contains("chest") ? $"{c.rr:0}" : Q;
            vitalVals[4].text = explorer || assessed.Contains("urine") ? $"{c.urine:0}<size=20>mL/h</size>" : Q;
            vitalVals[5].text = explorer || assessed.Contains("knee") ? (rf == 0 ? "0" : rf + "+") : Q;
            vitalVals[1].color = c.sys >= 160 || c.dia >= 110 ? Theme.VitalRed : Color.Lerp(Theme.VitalRed, Color.white, 0.4f);
            vitalVals[2].color = c.spo2 < 94 ? Theme.VitalRed : Theme.VitalCyan;
            vitalVals[3].color = (explorer || assessed.Contains("chest")) && c.rr < 16 ? Theme.VitalRed : Theme.VitalYellow;
            vitalVals[5].color = (explorer || assessed.Contains("knee")) && rf == 0 ? Theme.VitalRed : Theme.VitalYellow;
        }

        static int Hash(int a, int b, int c, int d, int e, int f, int g, int flags)
        {
            unchecked { return ((((((((17 * 31 + a) * 31 + b) * 31 + c) * 31 + d) * 31 + e) * 31 + f) * 31 + g) * 31) + flags; }
        }
    }
}
#endif
