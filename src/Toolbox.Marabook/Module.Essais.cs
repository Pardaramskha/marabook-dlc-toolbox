using System.Threading.Tasks;
using Marabook.App;

namespace Toolbox
{
    public sealed partial class Module
    {
        /// <summary>Les essais de bout en bout du module, joués DANS Marabook
        /// (« Marabook --probe » avec MARABOOK_PROBE_ONLY=module:toolbox).</summary>
        /// TOOLBOX_ESSAIS choisit : « reprises » (les vérifications venues des
        /// sondes de Marabook), « parcours » (les parcours par les gestes), ou
        /// rien : les deux.
        public async Task RunTrial(ITrialContext context)
        {
            var only = System.Environment.GetEnvironmentVariable("TOOLBOX_ESSAIS") ?? "";
            if (only == "" || only == "reprises") await Toolbox.Pdf.Essais.Reprises.Run(context);
            if (only == "" || only == "parcours") await Toolbox.Pdf.Essais.Parcours.Run(context);
            // 25/12 — « boites » : le socle (dépôt, lots, annulation) et les deux nouvelles boîtes.
            if (only == "" || only == "boites") await Toolbox.Essais.ParcoursBoites.Run(context);
            // 25/12 — « skins » : les écrans sous chaque skin, en captures à regarder. À la demande seulement.
            if (only == "skins") await Toolbox.Essais.ParcoursSkins.Run(context);
        }
    }
}
