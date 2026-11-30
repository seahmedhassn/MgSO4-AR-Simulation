#if MGSO4_READY
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>
    /// Rows of the Settings page: group, segmented control, switch row and slider row.
    /// Each widget draws itself in the design that is active (AppSettings.ClassicDesign):
    /// Classic uses the original cards, On/Off buttons and segmented bar; Bedside is a plain grouped
    /// list with a sliding pill, sliding switch knobs and fading slider rows.
    /// </summary>
    public static class SettingsWidgets
    {
        /// <summary>True while a slider is held, so the menu does not rebuild under the finger.</summary>
        public static bool Busy;

        static bool C => AppSettings.ClassicDesign;
        static Color Ink => C ? Theme.Text : Pal.Ink;
        static Color Sub => C ? Theme.SubText : Pal.Sub;

        class RowCount : MonoBehaviour { public int N; }

        /// <summary>A titled group of rows.</summary>
        public static RectTransform Group(Transform parent, string title)
        {
            if (C)
            {
                var card = UIKit.Card(parent, null, 36, 22);
                UIKit.MakeText(card, title, 32, Theme.Text, FontStyle.Bold);
                card.gameObject.AddComponent<RowCount>().N = 0;
                return card;
            }
            MenuUI.GroupTitle(parent, title);
            var sheet = MenuUI.Sheet(parent, 0, 0, 0);
            sheet.gameObject.AddComponent<RowCount>();
            return sheet;
        }

        /// <summary>New row inside a group (with a hairline above it in Bedside, from the second row on).</summary>
        public static RectTransform Row(Transform group, float spacing = 14)
        {
            var rc = group.GetComponent<RowCount>();
            if (!C && rc != null && rc.N > 0) MenuUI.Hair(group, 32);
            if (rc != null) rc.N++;
            var row = UIKit.NewRect("SettingRow", group);
            var v = UIKit.VStack(row, spacing, 0);
            if (!C) v.padding = new RectOffset(MenuUI.Inset, MenuUI.Inset, 26, 26);
            return row;
        }

        /// <summary>Label with an optional description; returns the column so a control can sit beside it.</summary>
        static RectTransform Labels(Transform parent, string label, string desc)
        {
            var col = MenuUI.Column(parent, 6);
            UIKit.MakeText(col, label, 30, Ink, C ? FontStyle.Bold : FontStyle.Normal);
            if (!string.IsNullOrEmpty(desc)) UIKit.MakeText(col, desc, 24, Sub);
            return col;
        }

        // ------------------------------------------------------------------ segmented control
        /// <summary>Label, description, then a full-width segmented control.</summary>
        public static RectTransform SegmentRow(Transform group, string label, string desc, string[] options, int index, Action<int> onSelect)
        {
            var row = Row(group);
            var head = MenuUI.HRow(row, 16);
            Labels(head.transform, label, desc);
            Segmented(row, options, index, onSelect);
            return row;
        }

        public static void Segmented(Transform parent, string[] options, int index, Action<int> onSelect)
        {
            if (C)
            {
                var seg = Widgets.MakeSegmented(parent, options, i => onSelect?.Invoke(i), 84);
                seg.Select(Mathf.Clamp(index, 0, options.Length - 1));
                return;
            }
            var track = MenuUI.Pill(parent, Pal.Track, "Segmented");
            UIKit.LE(track, 80, 80);
            var bar = track.gameObject.AddComponent<SegmentBar>();
            var pill = MenuUI.Pill(track.transform, Pal.Teal, "Selection");
            pill.raycastTarget = false;
            pill.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            bar.Pill = pill.rectTransform;
            var h = track.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(6, 6, 6, 6); h.spacing = 0;
            h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = true;
            MenuUI.Mirror(h);
            for (int i = 0; i < options.Length; i++)
            {
                int idx = i;
                var cell = UIKit.NewRect("Option", track.transform);
                var t = UIKit.MakeText(cell, options[i], 26, Pal.Ink, FontStyle.Bold, TextAnchor.MiddleCenter);
                UIKit.Stretch(t.rectTransform, 8, 0, 8, 0);
                bar.Labels.Add(t);
                MenuUI.Tappable(cell.gameObject, () =>
                {
                    if (bar.Index == idx) return;
                    bar.Select(idx, true);
                    onSelect?.Invoke(idx);
                });
            }
            bar.Select(Mathf.Clamp(index, 0, options.Length - 1), false);
        }

        /// <summary>Bedside segmented control: the teal pill slides to the chosen option (180 ms).</summary>
        public class SegmentBar : MonoBehaviour
        {
            public RectTransform Pill;
            public readonly List<Text> Labels = new List<Text>();
            public int Index = -1;
            float from, to, t = 1f;
            const float Dur = 0.18f, Inset = 0.006f;

            float SlotFor(int i) => L10n.IsRTL ? Labels.Count - 1 - i : i;

            public void Select(int i, bool animate)
            {
                Index = i;
                for (int k = 0; k < Labels.Count; k++) Labels[k].color = k == i ? Pal.OnAccent : Pal.Ink;
                float target = SlotFor(i);
                if (!animate || MenuMotion.Reduced || !isActiveAndEnabled) { from = to = target; t = 1f; Place(target); return; }
                from = Current(); to = target; t = 0f;
            }

            float Current()
            {
                int n = Mathf.Max(1, Labels.Count);
                return Pill.anchorMin.x * n;
            }

            void Place(float slot)
            {
                int n = Mathf.Max(1, Labels.Count);
                float w = 1f / n;
                // 6 px padding of the track is approximated by a small inset on each side
                Pill.anchorMin = new Vector2(slot * w, 0);
                Pill.anchorMax = new Vector2((slot + 1) * w, 1);
                Pill.offsetMin = new Vector2(slot == 0 ? 6 : 2, 6);
                Pill.offsetMax = new Vector2(slot >= n - 1 ? -6 : -2, -6);
            }

            void Update()
            {
                if (t >= 1f) return;
                t += Time.unscaledDeltaTime / Dur;
                Place(Mathf.Lerp(from, to, MenuMotion.OutCubic(t)));
                if (t >= 1f) Place(to);
            }
        }

        // ------------------------------------------------------------------ switch
        /// <summary>Label, description and a switch. Returns the row, so a slider row can be added under it.</summary>
        public static RectTransform SwitchRow(Transform group, string label, string desc, bool value, Action<bool> onChange)
        {
            var row = Row(group);
            var line = MenuUI.HRow(row, 20);
            Labels(line.transform, label, desc);
            if (C)
            {
                bool on = value;
                Button b = null;
                b = UIKit.MakeButton(line.transform, on ? "On" : "Off", on ? Theme.Primary : Theme.Neutral, () =>
                {
                    on = !on;
                    b.SetColor(on ? Theme.Primary : Theme.Neutral);
                    b.Label().text = L10n.T(on ? "On" : "Off");
                    onChange?.Invoke(on);
                }, 30, 80);
                UIKit.LE(b, 80, 80, -1, 150);
                return row;
            }
            var track = MenuUI.Pill(line.transform, value ? Pal.Teal : Pal.SwitchOff, "Switch");
            UIKit.LE(track, 62, 62, -1, 104, -1, 104);
            var knob = UIKit.MakeImage(track.transform, Color.white, false, "Knob");
            knob.sprite = UIKit.Circle; knob.raycastTarget = false;
            knob.rectTransform.anchorMin = knob.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            knob.rectTransform.sizeDelta = new Vector2(50, 50);
            var sw = track.gameObject.AddComponent<ToggleSwitch>();
            sw.Track = track; sw.Knob = knob.rectTransform;
            sw.Set(value, false);
            MenuUI.Tappable(track.gameObject, () =>
            {
                sw.Set(!sw.On, true);
                onChange?.Invoke(sw.On);
            });
            // the whole row toggles too, like a phone's own settings
            MenuUI.Tappable(line.gameObject, () =>
            {
                sw.Set(!sw.On, true);
                onChange?.Invoke(sw.On);
            });
            return row;
        }

        /// <summary>Bedside switch: the knob slides (150 ms ease-out) and the track colour crossfades.</summary>
        public class ToggleSwitch : MonoBehaviour
        {
            public Image Track;
            public RectTransform Knob;
            public bool On;
            float from, to, t = 1f;
            const float Dur = 0.15f, Travel = 21f;

            public void Set(bool on, bool animate)
            {
                On = on;
                float target = on ? 1f : 0f;
                if (!animate || MenuMotion.Reduced || !isActiveAndEnabled) { from = to = target; t = 1f; Apply(target); return; }
                from = Pos; to = target; t = 0f;
            }

            float Pos;
            void Apply(float k)
            {
                Pos = k;
                float dir = L10n.IsRTL ? -1f : 1f;
                Knob.anchoredPosition = new Vector2(dir * Mathf.Lerp(-Travel, Travel, k), 0);
                Track.color = Color.Lerp(Pal.SwitchOff, Pal.Teal, k);
            }

            void Update()
            {
                if (t >= 1f) return;
                t += Time.unscaledDeltaTime / Dur;
                Apply(Mathf.Lerp(from, to, MenuMotion.OutCubic(t)));
                if (t >= 1f) Apply(to);
            }
        }

        // ------------------------------------------------------------------ slider
        public class SliderHandle
        {
            public Slider Slider;
            public CanvasGroup Group;
            public void SetEnabled(bool on, bool animate = true)
            {
                Slider.interactable = on;
                Group.interactable = on; Group.blocksRaycasts = on;
                float a = on ? 1f : 0.4f;
                if (animate && !C) MenuMotion.FadeTo(Group, a, 0.15f);
                else Group.alpha = a;
            }
        }

        /// <summary>Slider under a switch row. onChange runs on every drag frame (must not save);
        /// onRelease runs once when the finger lifts (save the value and Preview there).</summary>
        public static SliderHandle SliderRow(Transform row, string label, float value, bool enabled, Action<float> onChange, Action onRelease)
        {
            // the label sits clear of the description above and close to its own slider
            var holder = UIKit.NewRect("SliderRow", row);
            var hv = UIKit.VStack(holder, 2, 0);
            hv.padding = new RectOffset(0, 0, 10, 0);
            var g = holder.gameObject.AddComponent<CanvasGroup>();
            UIKit.MakeText(holder, label, 26, Ink);
            // round 48 px knob on a 10 px track; fills from the right in Arabic
            var s = UIKit.MakeSlider(holder, 0f, 1f, Mathf.Clamp01(value), v => onChange?.Invoke(v), 64, true, 48f, 10f);
            if (!C)
            {
                var bg = s.transform.Find("Background");
                if (bg != null) { var im = bg.GetComponent<Image>(); if (im != null) im.color = Pal.Hairline; }
                if (s.fillRect != null) { var fi = s.fillRect.GetComponent<Image>(); if (fi != null) fi.color = Pal.Teal; }
            }
            if (s.handleRect != null)
            {
                var hi = s.handleRect.GetComponent<Image>();
                if (hi != null)
                {
                    // the knob is a 48 px circle in the hairline colour with a white 44 px face on it:
                    // a 2 px round edge, so the white knob reads on a white sheet
                    hi.color = C ? Theme.Border : Pal.BoxOpen;
                    var face = UIKit.NewRect("Face", hi.transform).gameObject.AddComponent<Image>();
                    face.sprite = UIKit.Circle; face.type = Image.Type.Simple; face.preserveAspect = true;
                    face.color = Color.white; face.raycastTarget = false;
                    var fr = face.rectTransform; fr.anchorMin = fr.anchorMax = new Vector2(0.5f, 0.5f);
                    fr.sizeDelta = new Vector2(44f, 44f);
                }
            }
            var rel = s.gameObject.AddComponent<SliderRelease>();
            rel.OnRelease = onRelease;
            var h = new SliderHandle { Slider = s, Group = g };
            h.SetEnabled(enabled, false);
            return h;
        }

        class SliderRelease : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
        {
            public Action OnRelease;
            bool held;
            public void OnPointerDown(PointerEventData e) { held = true; Busy = true; }
            public void OnPointerUp(PointerEventData e)
            {
                if (!held) return;
                held = false; Busy = false;
                OnRelease?.Invoke();
            }
            // page closed mid-drag: no release will come, so persist the value set by the drag
            void OnDisable() { if (held) { held = false; Busy = false; PlayerPrefs.Save(); } }
        }

        // ------------------------------------------------------------------ plain text and buttons
        public static Text Note(Transform parent, string text)
        {
            return UIKit.MakeText(parent, text, 24, Sub, FontStyle.Normal, TextAnchor.MiddleCenter);
        }
    }
}
#endif
