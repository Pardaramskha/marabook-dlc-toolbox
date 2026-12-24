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
            if (only != "parcours") await Toolbox.Pdf.Essais.Reprises.Run(context);
            if (only != "reprises") await Toolbox.Pdf.Essais.Parcours.Run(context);
        }
    }
}
