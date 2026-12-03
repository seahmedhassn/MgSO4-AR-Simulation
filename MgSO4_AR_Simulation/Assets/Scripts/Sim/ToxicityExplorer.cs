#if MGSO4_READY
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>
    /// The "Toxicity explorer" tab: a serum magnesium slider (1.7 to 35 mg/dL) that drives the monitor and
    /// the patient, with the list of toxicity signs, the patient status and the recommended action.
    /// </summary>
    public class ToxicityExplorer
    {
        readonly ARSimController sim;
        readonly Ward ward;
        readonly VitalsMonitor monitor;

        // explorer state
        float explorerMg = 6f;
        Slider explorerSlider;

        public ToxicityExplorer(ARSimController sim, Ward ward, VitalsMonitor monitor)
        {
            this.sim = sim;
            this.ward = ward;
            this.monitor = monitor;
        }

        /// <summary>The slider is gone (other tab or HUD rebuilt).</summary>
        public void ForgetSlider() => explorerSlider = null;

        /// <summary>
        /// Sets the serum magnesium. When the explorer is open, its slider moves (no rebuild: the panel stays
        /// still) and true is returned; otherwise the value is used the next time the explorer opens.
        /// </summary>
        public bool SetMg(float mg, bool isOpen)
        {
            explorerMg = mg;
            if (isOpen && explorerSlider != null) { explorerSlider.value = mg; return true; }
            return false;
        }

        /// <summary>
        /// Toxicity explorer. Every block has a fixed height, so moving the slider never resizes the panel
        /// (a resizing panel moved the slider under the finger and made it shake). The alert list is
        /// recoloured only when the number of signs changes, with one short colour fade, and then stays still.
        /// </summary>
        public void Show()
        {
            var sheetContent = sim.Hud.SheetContent;
            UIKit.Clear(sheetContent);
            sim.Sheet.Detach();
            ward.Highlight(null);
            ward.Seizing = false;
            monitor.ShowMgOnMonitor = true;
            var ci = CultureInfo.InvariantCulture;

            // header row: "Serum magnesium" ... value + conversions
            var head = UIKit.Row(sheetContent, 96, 10);
            var hh = head.GetComponent<HorizontalLayoutGroup>(); hh.childForceExpandWidth = false; hh.childAlignment = TextAnchor.MiddleLeft;
            var title = UIKit.MakeText(head, "Serum magnesium", 40, Theme.Text, FontStyle.Bold, TextAnchor.MiddleLeft);
            UIKit.LE(title, -1, -1, -1, -1, 1);
            var valueCol = UIKit.NewRect("Value", head);
            UIKit.VStack(valueCol, 0, 0, TextAnchor.MiddleRight);
            UIKit.LE(valueCol, 96, 96, -1, 400);
            var valueMain = UIKit.MakeText(valueCol, "", 36, Theme.Text, FontStyle.Bold, TextAnchor.MiddleRight);
            valueMain.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIKit.LE(valueMain, 50, 50);
            var valueSub = UIKit.MakeText(valueCol, "", 24, Theme.SubText, FontStyle.Normal, TextAnchor.MiddleRight);
            valueSub.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIKit.LE(valueSub, 34, 34);

            // gradient slider: green (therapeutic) -> amber -> red (toxic)
            var sliderHolder = UIKit.NewRect("GradSlider", sheetContent);
            UIKit.LE(sliderHolder, 120, 120);
            var zone = UIKit.MakeText(sliderHolder, "Toxic", 24, Theme.Danger, FontStyle.Bold, TextAnchor.UpperCenter);
            UIKit.Anchor(zone.rectTransform, new Vector2(0.25f, 0.72f), new Vector2(0.75f, 1f), Vector2.zero, Vector2.zero);
            var trackA = UIKit.MakeImage(sliderHolder, Color.white, true, "TrackA");
            UIKit.Anchor(trackA.rectTransform, new Vector2(0, 0.42f), new Vector2(0.24f, 0.62f), new Vector2(34, 0), Vector2.zero);
            UIGradient.On(trackA, Theme.Success, Theme.Accent, true);
            var trackB = UIKit.MakeImage(sliderHolder, Color.white, true, "TrackB");
            UIKit.Anchor(trackB.rectTransform, new Vector2(0.23f, 0.42f), new Vector2(1f, 0.62f), Vector2.zero, new Vector2(-34, 0));
            UIGradient.On(trackB, Theme.Accent, Theme.Danger, true);
            foreach (var (pos, txt) in new[] { (0f, "1.7"), (0.26f, "10.5"), (1f, "35") })
            {
                var t = UIKit.MakeText(sliderHolder, txt, 22, Theme.SubText, FontStyle.Normal, TextAnchor.LowerCenter);
                UIKit.Anchor(t.rectTransform, new Vector2(pos, 0), new Vector2(pos, 0.38f), new Vector2(-50, 0), new Vector2(50, 0));
            }
            var slider = UIKit.MakeSlider(sliderHolder, 1.7f, 35f, explorerMg, null, 120);
            explorerSlider = slider;
            var srt = (RectTransform)slider.transform; UIKit.Stretch(srt);
            Object.Destroy(srt.GetComponent<LayoutElement>());
            foreach (var img in slider.GetComponentsInChildren<Image>())
                if (img.name == "Background" || img.name == "Fill") img.color = new Color(1, 1, 1, 0);
            var handleImg = slider.handleRect.GetComponent<Image>();
            handleImg.sprite = UIKit.Circle; handleImg.type = Image.Type.Simple; handleImg.color = Color.white;
            slider.handleRect.anchorMin = new Vector2(0, 0.3f); slider.handleRect.anchorMax = new Vector2(0, 0.74f); slider.handleRect.sizeDelta = new Vector2(52, 0);
            Widgets.Border(slider.handleRect, Theme.Navy);

            var presets = UIKit.Row(sheetContent, 80, 10);
            foreach (var p in new[] { 2f, 7f, 10f, 14f, 20f, 32f })
            {
                float pv = p;
                UIKit.MakeButton(presets, pv.ToString("0", ci), Theme.Neutral, () => slider.value = pv, 28, 80);
            }

            // alerts card: a fixed list of every toxicity sign; the signs present are coloured
            var alertsCard = UIKit.Card(sheetContent, Theme.Surface, 0, 0);
            alertsCard.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var alertHead = UIKit.MakeImage(alertsCard, Theme.Success, false, "AlertHead");
            UIKit.LE(alertHead, 72, 72);
            var ah = alertHead.gameObject.AddComponent<HorizontalLayoutGroup>();
            ah.padding = new RectOffset(26, 26, 14, 14); ah.spacing = 14; ah.childAlignment = TextAnchor.MiddleLeft;
            ah.childControlWidth = ah.childControlHeight = true; ah.childForceExpandWidth = ah.childForceExpandHeight = false;
            UIKit.MakeIcon(alertHead.transform, "info", Color.white, 38);
            var alertHeadText = UIKit.MakeText(alertHead.transform, "", 30, Color.white, FontStyle.Bold, TextAnchor.MiddleLeft);
            alertHeadText.horizontalOverflow = HorizontalWrapMode.Overflow;
            var rowBg = new List<Image>();
            var rowDot = new List<Image>();
            var rowText = new List<Text>();
            var rowSigns = new List<int>();
            for (int k = 2; k < VitalsMonitor.ToxTable.Length; k++)      // first two rows are reference ranges, not signs
            {
                var tr = VitalsMonitor.ToxTable[k];
                var row = UIKit.MakeImage(alertsCard, Theme.Surface, false, "Alert" + k);
                UIKit.LE(row, 58, 58);
                var rh = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                rh.padding = new RectOffset(28, 28, 8, 8); rh.spacing = 16; rh.childAlignment = TextAnchor.MiddleLeft;
                rh.childControlWidth = rh.childControlHeight = true; rh.childForceExpandWidth = false; rh.childForceExpandHeight = false;
                var dot = UIKit.MakeImage(row.transform, Theme.Border, false, "Dot");
                dot.sprite = UIKit.Circle; dot.raycastTarget = false;
                UIKit.LE(dot, 18, 18, -1, 18, -1, 18);
                var txt = UIKit.MakeText(row.transform, L10n.T(tr.sign) + "   <size=22>" + string.Format(L10n.T("from {0} mg/dL"), tr.lo.ToString("0.#", ci)) + "</size>",
                    26, Theme.SubText, FontStyle.Bold, TextAnchor.MiddleLeft);
                txt.horizontalOverflow = HorizontalWrapMode.Overflow;
                UIKit.LE(txt, 40, 40, -1, -1, 1);
                rowBg.Add(row); rowDot.Add(dot); rowText.Add(txt); rowSigns.Add(k);
            }

            // patient status + recommended action (fixed heights)
            var statusRow = UIKit.Card(sheetContent, Theme.Surface, 22, 6);
            var sr = UIKit.Row(statusRow, 60, 10);
            var srh = sr.GetComponent<HorizontalLayoutGroup>(); srh.childForceExpandWidth = false; srh.childAlignment = TextAnchor.MiddleLeft;
            var stl = UIKit.MakeText(sr, "Patient status", 30, Theme.Text, FontStyle.Bold, TextAnchor.MiddleLeft);
            UIKit.LE(stl, -1, -1, -1, -1, 1);
            var chip = UIKit.Chip(sr, "", Theme.SuccessBg, 26);
            var chipImg = chip.GetComponent<Image>();
            var chipText = chip.GetComponentInChildren<Text>();
            var actionCard = UIKit.Card(sheetContent, Theme.InfoBg, 26, 6);
            var ar = UIKit.Row(actionCard, -1, 18);
            var arh = ar.GetComponent<HorizontalLayoutGroup>(); arh.childForceExpandWidth = false; arh.childForceExpandHeight = false; arh.childAlignment = TextAnchor.MiddleLeft;
            Object.Destroy(ar.GetComponent<LayoutElement>());
            UIKit.IconBadge(ar, "info", Theme.Blue, 72);
            var action = UIKit.MakeText(ar, "", 28, Theme.Text, FontStyle.Normal, TextAnchor.MiddleLeft);
            UIKit.LE(action, 176, 176, -1, -1, 1);
            UIKit.MakeText(sheetContent, "<i>" + L10n.T("Tap the knee to test the reflex and watch the breathing rate. Source: AHRQ table, adapted from Simpson 2004.") + "</i>", 23, Theme.SubText);

            int lastZone = -1, lastCount = -1, lastStatus = -1;
            bool first = true;
            System.Action<float> apply = mg =>
            {
                explorerMg = mg;
                var v = Vitals.FromSerumMg(mg);
                v.urine = 40;
                monitor.SetTarget(v);
                valueMain.text = mg.ToString("0.0", ci) + " mg/dL";
                valueSub.text = (mg / 1.215f).ToString("0.0", ci) + " mEq/L  |  " + (mg / 2.43f).ToString("0.00", ci) + " mmol/L";
                float fade = first ? 0f : 0.4f;

                int zoneNow = mg >= 9.5f ? 2 : mg >= 5f ? 1 : 0;
                if (zoneNow != lastZone)
                {
                    lastZone = zoneNow;
                    SimFade.To(valueMain, zoneNow == 2 ? Theme.Danger : zoneNow == 1 ? Theme.Success : Theme.AccentText, fade);
                }

                int count = 0;
                foreach (var k in rowSigns) if (mg >= VitalsMonitor.ToxTable[k].lo) count++;
                if (count != lastCount)
                {
                    lastCount = count;
                    for (int r = 0; r < rowSigns.Count; r++)
                    {
                        int k = rowSigns[r];
                        bool on = mg >= VitalsMonitor.ToxTable[k].lo;
                        var sev = Color.Lerp(Theme.Accent, Theme.Danger, Mathf.InverseLerp(2, 8, k));
                        SimFade.To(rowBg[r], on ? Color.Lerp(Theme.Surface, sev, Theme.IsDark ? 0.22f : 0.14f) : Theme.Surface, fade);
                        SimFade.To(rowDot[r], on ? sev : Theme.Border, fade);
                        var tc = Theme.SubText; if (!on) tc.a = 0.55f;
                        SimFade.To(rowText[r], on ? Theme.Text : tc, fade);
                    }
                    int level = count == 0 ? 0 : mg >= 12f ? 2 : 1;
                    SimFade.To(alertHead, level == 0 ? Theme.Success : level == 2 ? Theme.Danger : Theme.Accent, fade);
                    alertHeadText.text = count == 0 ? L10n.T("No signs of toxicity")
                        : count == 1 ? L10n.T("1 sign of toxicity")
                        : string.Format(L10n.T("{0} signs of toxicity"), count);
                }

                int status = mg < 5f ? 0 : mg < 8f ? 1 : mg < 30f ? 2 : 3;
                if (status != lastStatus)
                {
                    lastStatus = status;
                    chipText.text = L10n.T(status == 0 ? "Below therapeutic range" : status == 1 ? "Therapeutic" : status == 2 ? "Toxic" : "Cardiac arrest");
                    SimFade.To(chipImg, status == 1 ? Theme.SuccessBg : status == 0 ? Theme.WarnBg : Theme.DangerBg, fade);
                    SimFade.To(chipText, status == 1 ? Theme.Success : status == 0 ? Theme.AccentText : Theme.Danger, fade);
                }
                string at, ab;
                if (mg < 5f) { at = "Check the dose and the infusion"; ab = "Below the therapeutic range. Seizure protection may not be enough."; }
                else if (mg <= 8f) { at = "Continue hourly monitoring"; ab = "RR 16/min or more, patellar reflexes present, urine 30 mL/h or more."; }
                else if (mg < 12f) { at = "Stop MgSO4 and tell the doctor"; ab = "Check urine output and serum Mg. Prepare calcium gluconate."; }
                else if (mg < 30f) { at = "Give calcium gluconate"; ab = "1 g (10 mL of 10%) IV slowly. Give oxygen, call for help and support breathing."; }
                else { at = "Start resuscitation"; ab = "Calcium gluconate, advanced airway and the cardiac arrest protocol."; }
                string actionText = "<b>" + L10n.T(at) + "</b>\n" + L10n.T(ab);
                if (action.text != actionText) action.text = actionText;
                first = false;
            };
            slider.onValueChanged.AddListener(v => apply(v));
            apply(explorerMg);
            sim.Hud.SheetScroll.verticalNormalizedPosition = 1f;
        }
    }
}
#endif
