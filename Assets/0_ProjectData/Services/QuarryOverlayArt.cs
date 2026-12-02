using UnityEngine;

namespace Bulldozer.Services
{
    // Art for the runtime-built services overlay (internet gate, purchase status, ad countdown, reward button).
    // Lives in Resources because the overlay is added at runtime and can appear before gameplay UI exists.
    // Swap these references to re-skin every service panel at once.
    [CreateAssetMenu(menuName = "Quarry/Overlay Art")]
    public sealed class QuarryOverlayArt : ScriptableObject
    {
        public TMPro.TMP_FontAsset boldFont, bodyFont;
        public Sprite panel, button, strip, warning, spinner, play;
        [Min(.1f)] public float panelMultiplier = 1, buttonMultiplier = 1, stripMultiplier = 2.4f;
    }
}
