using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Marabook.App;

namespace Toolbox
{
    /// <summary>LES BOUTONS DES OUTILS (24/12/2026). Ceux de Marabook
    /// (Buttons.cs) ne prennent jamais le focus — « le clavier reste au
    /// texte » : c'est voulu autour d'un éditeur, mais dans un outil de
    /// l'Atelier il n'y a pas de texte à protéger, et sans focus un bouton ne
    /// s'atteint ni par Tab ni par la barre d'espace. Les essais de bout en
    /// bout l'ont montré : « Choisir un PDF… » et « Enregistrer sous… » étaient
    /// hors de portée du clavier. Les outils de la Toolbox passent donc par
    /// ici : les mêmes boutons, qu'on peut atteindre au clavier.</summary>
    internal static class ToolButtons
    {
        public static Button Icon(string icon, string tooltip, double height, Buttons.Look look) { return Reach(Buttons.Icon(icon, tooltip, height, look)); }
        public static Button Text(string label, string tooltip, double height, Buttons.Look look) { return Reach(Buttons.Text(label, tooltip, height, look)); }
        public static Button IconText(string icon, string label, string tooltip, double height, Buttons.Look look) { return Reach(Buttons.IconText(icon, label, tooltip, height, look)); }
        public static ToggleButton IconTextToggle(string icon, string label, string tooltip, double height) { return Reach(Buttons.IconTextToggle(icon, label, tooltip, height)); }
        public static ToggleButton IconTextToggle(string icon, string label, string tooltip, double height, Buttons.Look look) { return Reach(Buttons.IconTextToggle(icon, label, tooltip, height, look)); }

        private static T Reach<T>(T button) where T : Button
        {
            button.Focusable = true;
            return button;
        }
    }
}
