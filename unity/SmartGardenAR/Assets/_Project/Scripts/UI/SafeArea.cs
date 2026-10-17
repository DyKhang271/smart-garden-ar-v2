using System;
using System.Collections.Generic;
using SmartGarden.Data;
using SmartGarden.Util;
using UnityEngine;
using UnityEngine.UI;

namespace SmartGarden.UI
{
    public sealed class SafeArea : MonoBehaviour
    {
        Rect last; Vector2 size;
        void OnEnable() => Apply();
        void Update() { if (last != Screen.safeArea || size != new Vector2(Screen.width, Screen.height)) Apply(); }
        void Apply()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return;
            last = Screen.safeArea; size = new Vector2(Screen.width, Screen.height);
            var rt = (RectTransform)transform; rt.anchorMin = last.position / size; rt.anchorMax = (last.position + last.size) / size; rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
