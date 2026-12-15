using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace Lochness.UI
{
    /// <summary>Creates an EventSystem (new Input System UI module) if the scene has none, so menus get clicks.</summary>
    public static class UiEventSystem
    {
        public static void Ensure()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            go.transform.SetAsLastSibling();
        }
    }
}
