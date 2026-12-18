using System.Collections.Generic;
using HarmonyLib;
using UnityEngine.EventSystems;

namespace AC.Core
{
    /// <summary>
    /// IMGUI does not stop the game's uGUI from receiving the same click. Every uGUI input module finds its target
    /// through EventSystem.RaycastAll, so emptying its results while the pointer is over the menu means nothing
    /// under the menu gets clicked. (Disabling the EventSystem did not work: UnityExplorer's UniverseLib turns it
    /// back on.)
    /// </summary>
    [HarmonyPatch(typeof(EventSystem), nameof(EventSystem.RaycastAll))]
    internal static class BlockClicksUnderMenu
    {
        private static void Postfix(List<RaycastResult> raycastResults)
        {
            if (ModMenu.PointerOverMenu)
                raycastResults.Clear();
        }
    }
}
