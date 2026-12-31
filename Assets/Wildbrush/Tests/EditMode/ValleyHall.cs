using System.IO;
using System.Text;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
    /// <summary>A valley on a <see cref="Table"/> for tests of a few sessions: the first shares, the others come.</summary>
    public sealed class ValleyHall
    {
        public readonly Table Table = new Table();
        public string Code { get; private set; }

        private string Address => "table/valley/" + Code + "/play";

        public TogetherSession First(IWire wire, AdventureState state)
        {
            IStore store = Table.Store(Key('a'));
            Code = (string)WireText.Read(Encoding.UTF8.GetString(store.Ask("POST", "/valley", null).Result.Body))["code"];
            store.Ask("PUT", "/valley/" + Code + "/land", new byte[] { 1 });
            TogetherSession first = TogetherSession.Share(wire, Address, store, null, Code, "Ana", Key('a'), state);
            first.Aside = false;
            return first;
        }

        public TogetherSession Come(IWire wire, string name, char key)
        {
            // No disk here: the land comes from the server each time.
            TogetherSession one = TogetherSession.Enter(wire, Address, Table.Store(Key(key)), null, Code, name, Key(key));
            one.Aside = false;
            return one;
        }

        public static string Key(char c) => new string(c, 32);
    }
}
