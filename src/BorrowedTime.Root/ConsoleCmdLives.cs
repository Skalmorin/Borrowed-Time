using System.Collections.Generic;

namespace BorrowedTimeRoot
{
    /// <summary>
    /// `lives` console command. Lives here (not in the core) because the game only discovers
    /// console commands in DLLs it loaded itself. It just forwards the text to the core.
    /// </summary>
    public class ConsoleCmdLives : ConsoleCmdAbstract
    {
        public override string[] getCommands() => new[] { "lives" };

        public override string getDescription() => "Lives mod: show or change your spare lives.";

        public override string getHelp() =>
            "lives            - show your spare lives and the active settings\n" +
            "lives set <n>    - set your spare lives\n" +
            "lives add <n>    - add (or with a negative number, remove) spare lives\n" +
            "lives reload     - re-read Mods/BorrowedTime/settings.xml";

        // Lives are kept on the local player, so the command must run on the client.
        public override bool IsExecuteOnClient => true;

        public override void Execute(List<string> _params, CommandSenderInfo _senderInfo)
        {
            SingletonMonoBehaviour<SdtdConsole>.Instance.Output(CoreBridge.Invoke(string.Join(" ", _params)));
        }
    }
}
