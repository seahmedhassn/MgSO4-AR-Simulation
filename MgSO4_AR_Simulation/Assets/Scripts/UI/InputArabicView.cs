#if MGSO4_READY
using UnityEngine;
using UnityEngine.UI;

namespace MgSO4AR
{
    /// <summary>
    /// Unity's InputField draws typed Arabic as separate, left-to-right letters. While the field is not
    /// being edited, this shows a shaped right-to-left copy of the text instead. Added by UIKit.MakeInput
    /// to every text box.
    /// </summary>
    public class InputArabicView : MonoBehaviour
    {
        InputField input;
        Text view;
        string last;
        Color typedColor;

        public static void Attach(InputField input)
        {
            var v = input.gameObject.AddComponent<InputArabicView>();
            v.input = input;
            v.typedColor = input.textComponent.color;
            var rt = UIKit.NewRect("ArabicView", input.transform);
            v.view = rt.gameObject.AddComponent<Text>();
            var src = input.textComponent;
            v.view.font = AppFonts.ArabicFor(src.font) ?? LText.ArabicFont ?? src.font;
            v.view.fontSize = src.fontSize;
            v.view.color = src.color;
            v.view.alignment = TextAnchor.MiddleRight;
            v.view.horizontalOverflow = HorizontalWrapMode.Overflow;
            v.view.verticalOverflow = VerticalWrapMode.Overflow;
            v.view.supportRichText = false;
            v.view.raycastTarget = false;
            var s = src.rectTransform;
            rt.anchorMin = s.anchorMin; rt.anchorMax = s.anchorMax;
            rt.offsetMin = s.offsetMin; rt.offsetMax = s.offsetMax;
            v.view.enabled = false;
        }

        void LateUpdate()
        {
            if (input == null || view == null) return;
            string t = input.text ?? "";
            bool show = !input.isFocused && t.Length > 0 && ArabicShaper.ContainsArabic(t);
            if (show && t != last) { last = t; view.text = ArabicShaper.ToVisual(ArabicShaper.Shape(t), null); }
            if (view.enabled != show)
            {
                view.enabled = show;
                var c = typedColor; c.a = show ? 0f : typedColor.a;      // hide the unshaped letters underneath
                input.textComponent.color = c;
            }
        }
    }
}
#endif
