using System.Collections.Generic;
using System.Globalization;

namespace WarpSpeedChic
{
    static class Strings
    {
        public static readonly Dictionary<string, Dictionary<string, string>> Texts = new Dictionary<string, Dictionary<string, string>>
        {
            { "en", new Dictionary<string, string>
            {
                { "Subtitle", "Tick what to close before you play." },
                { "RamFree", "RAM free" },
                { "VramFree", "VRAM free" },
                { "App", "App" },
                { "Suggested", "Suggested" },
                { "TickSuggested", "Tick suggested" },
                { "Refresh", "Refresh" },
                { "CheckUpdates", "Check for updates" },
                { "Start", "Start game mode" },
                { "Done", "Done playing" },
                { "Update", "Update to {0}" },
                { "Looking", "Looking at what's running…" },
                { "Closing", "Closing apps…" },
                { "Reopening", "Reopening apps…" },
                { "Updating", "Downloading the update…" },
                { "Nothing", "None of your other apps are running." },
                { "AllSet", "All set, you're now Warp Speed Chic!" },
                { "FreedRam", "{0} of RAM freed." },
                { "FreedBoth", "{0} of RAM and {1} of VRAM freed." },
                { "StillOpen", "Still open: {0}." },
                { "Declined", "Without admin permission, some apps may reopen by themselves." },
                { "WelcomeBack", "Your apps are open again." },
                { "NotReopened", "Could not reopen: {0}. You can open them yourself." },
                { "UpdateFailed", "The update did not install. Opening the download page instead." },
                { "ForceTitle", "Close anyway?" },
                { "Force", "Still open, maybe with unsaved work:\n\n{0}\n\nClose anyway? Unsaved work will be lost." },
                { "SkipPrompt", "Skip the admin prompt" },
                { "Changing", "Waiting for Windows permission…" },
                { "PermissionOn", "Done. Windows won't ask again for these apps." },
                { "PermissionOff", "Permission removed. Windows will ask each time." },
                { "PermissionFailed", "Nothing was changed." },
                { "PermissionTitle", "Allow this once?" },
                { "PermissionWhy", "{0}: closing or starting these needs admin permission, because Windows itself keeps them running. You can allow it once instead of every time." },
                { "PermissionWhat", "What \"Always allow\" adds to your PC" },
                { "PermissionAdds", "A small helper in Program Files and a Windows scheduled task that runs it. The helper can only close or start the apps named above. It can't do anything else as administrator." },
                { "PermissionRisk", "Other programs on your account could also use it to close or start those apps." },
                { "PermissionUndo", "Windows asks again only after WarpSpeedChic updates. To remove everything, untick \"Skip the admin prompt\"." },
                { "Always", "Always allow" },
                { "JustNow", "Only this time" },
                { "Cancel", "Cancel" },
                { "AlreadyOpen", "WarpSpeedChic is already open." },
                { "Error", "Something went wrong: {0}" }
            } },
            { "pt", new Dictionary<string, string>
            {
                { "Subtitle", "Marque o que fechar antes de jogar." },
                { "RamFree", "RAM livre" },
                { "VramFree", "VRAM livre" },
                { "App", "App" },
                { "Suggested", "Sugerido" },
                { "TickSuggested", "Marcar sugeridos" },
                { "Refresh", "Atualizar lista" },
                { "CheckUpdates", "Buscar atualizações" },
                { "Start", "Ativar modo jogo" },
                { "Done", "Parei de jogar" },
                { "Update", "Atualizar para {0}" },
                { "Looking", "Vendo o que está aberto…" },
                { "Closing", "Fechando apps…" },
                { "Reopening", "Reabrindo apps…" },
                { "Updating", "Baixando a atualização…" },
                { "Nothing", "Nenhum outro app seu está aberto." },
                { "AllSet", "Tudo pronto, agora você está Warp Speed Chic!" },
                { "FreedRam", "{0} de RAM liberados." },
                { "FreedBoth", "{0} de RAM e {1} de VRAM liberados." },
                { "StillOpen", "Continuam abertos: {0}." },
                { "Declined", "Sem a permissão de administrador, alguns apps podem reabrir sozinhos." },
                { "WelcomeBack", "Seus apps estão abertos de novo." },
                { "NotReopened", "Não foi possível reabrir: {0}. Você pode abrir manualmente." },
                { "UpdateFailed", "A atualização não foi instalada. Abrindo a página de download." },
                { "ForceTitle", "Fechar mesmo assim?" },
                { "Force", "Ainda abertos, talvez com trabalho não salvo:\n\n{0}\n\nFechar mesmo assim? O que não foi salvo será perdido." },
                { "SkipPrompt", "Pular aviso de admin" },
                { "Changing", "Aguardando a permissão do Windows…" },
                { "PermissionOn", "Pronto. O Windows não vai mais perguntar sobre esses apps." },
                { "PermissionOff", "Permissão removida. O Windows vai perguntar toda vez." },
                { "PermissionFailed", "Nada foi alterado." },
                { "PermissionTitle", "Permitir uma vez só?" },
                { "PermissionWhy", "{0}: fechar ou abrir esses apps exige permissão de administrador, porque o próprio Windows os mantém funcionando. Você pode permitir uma vez só, em vez de toda vez." },
                { "PermissionWhat", "O que \"Sempre permitir\" adiciona ao seu PC" },
                { "PermissionAdds", "Um pequeno auxiliar em Arquivos de Programas e uma tarefa agendada do Windows que o executa. Ele só consegue fechar ou abrir os apps citados acima. Não faz mais nada como administrador." },
                { "PermissionRisk", "Outros programas da sua conta também poderiam usá-lo para fechar ou abrir esses apps." },
                { "PermissionUndo", "O Windows só pergunta de novo depois que o WarpSpeedChic for atualizado. Para remover tudo, desmarque \"Pular aviso de admin\"." },
                { "Always", "Sempre permitir" },
                { "JustNow", "Só desta vez" },
                { "Cancel", "Cancelar" },
                { "AlreadyOpen", "O WarpSpeedChic já está aberto." },
                { "Error", "Algo deu errado: {0}" }
            } }
        };

        public static string Language
        {
            get { return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pt" ? "pt" : "en"; }
        }

        public static string Get(string key)
        {
            return Texts[Language][key];
        }
    }
}
