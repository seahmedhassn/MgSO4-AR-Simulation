#if MGSO4_READY
using UnityEngine;

namespace MgSO4AR
{
    /// <summary>Settings > Update history: every version, newest first, from Core/ReleaseNotes.cs.</summary>
    public partial class MenuController
    {
        void UpdateHistoryPage()
        {
            SetTitle("Update history");
            UIKit.MakeText(body, "What changed in each version of the app.", 26, Sub);
            foreach (var r in ReleaseNotes.All)
            {
                var c = Card(body, 30, 10);
                string head = "<b>" + string.Format(L10n.T("Version {0}"), r.Version) + "</b>  <size=22>" + r.Date + "</size>";
                if (r.Version == Application.version) head += "  " + Badges.Tag(false);
                UIKit.MakeText(c, head, 32, Ink);
                foreach (ReleaseNotes.Kind kind in System.Enum.GetValues(typeof(ReleaseNotes.Kind)))
                {
                    bool any = false;
                    foreach (var n in r.Notes)
                    {
                        if (n.Kind != kind || !n.Visible) continue;
                        if (!any) { UIKit.MakeText(c, "<b>" + L10n.T(ReleaseNotes.KindLabel(kind)) + "</b>", 27, Accent); any = true; }
                        UIKit.MakeText(c, "•  " + L10n.T(n.Text), 25, Ink);
                    }
                }
            }
        }

        /// <summary>Settings: the app version and a button to the update history.</summary>
        void UpdateHistoryButton(Transform parent)
        {
            Btn(parent, "Update history", () => Go(UpdateHistoryPage), Bk.Secondary, Theme.Neutral, 32, 100);
            UIKit.MakeText(parent, string.Format(L10n.T("Version {0}"), Application.version), 24, Sub, FontStyle.Normal, TextAnchor.MiddleCenter);
        }
    }
}
#endif
