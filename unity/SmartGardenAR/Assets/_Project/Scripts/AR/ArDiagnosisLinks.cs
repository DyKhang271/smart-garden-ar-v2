using System;
using System.Linq;
using SmartGarden.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SmartGarden.UI
{
    public sealed class ArDiagnosisLinks : MonoBehaviour, IPointerClickHandler
    {
        string[] urls = Array.Empty<string>();

        public string Bind(SourceLink[] sources)
        {
            var valid = (sources ?? Array.Empty<SourceLink>()).Where(source => IsWebUrl(source?.Url)).ToArray();
            urls = valid.Select(source => source.Url).ToArray();
            return string.Join("\n\n", valid.Select((source, index) => "<link=\"" + index + "\"><color=#256AAB><u>" +
                (source.Title ?? "Nguồn tham khảo").Replace("<", "").Replace(">", "") + "</u></color></link>"));
        }

        public static bool IsWebUrl(string url) => Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == "https" || uri.Scheme == "http");

        public void OnPointerClick(PointerEventData eventData)
        {
            var text = GetComponent<TMP_Text>();
            var index = TMP_TextUtilities.FindIntersectingLink(text, eventData.position, eventData.pressEventCamera);
            if (index < 0 || !int.TryParse(text.textInfo.linkInfo[index].GetLinkID(), out var source) || source < 0 || source >= urls.Length) return;
            Application.OpenURL(urls[source]);
        }
    }
}
