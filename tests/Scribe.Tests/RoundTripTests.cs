using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Xunit;

namespace Scribe.Tests
{
    // Save, load, save, load ... must not grow the node. Scribe 0.1.1 kept KSP's own "name" and "scene" lines as unknown values and
    // wrote them back; KSP adds up every "scene" line on load, so the line doubled at each scene change (1.5 MB after an evening,
    // a save of 220 s). 138 unit tests passed because none of them saved a node that already held KSP's keys, more than once.
    public class RoundTripTests
    {
        // What KSP does around a SCENARIO module: it writes "name" and "scene" itself, then calls OnSave (the module appends);
        // on load it adds up EVERY "scene" line into one list (ProtoScenarioModule), then calls OnLoad with the node.
        sealed class FakeKsp
        {
            public List<int> TargetScenes = new List<int> { 5, 7, 6, 8 };

            public SaveNode Save(Ledger ledger)
            {
                var node = new SaveNode();
                node.AddValue("name", "ScribeModule");
                node.AddValue("scene", string.Join(", ", TargetScenes));
                LedgerStore.Save(ledger, node);   // the module's OnSave
                return node;
            }

            public Ledger Load(SaveNode node)
            {
                TargetScenes = new List<int>();
                foreach (var v in node.Values.Where(v => v.Key == "scene"))
                    TargetScenes.AddRange(v.Value.Split(',').Select(x => int.Parse(x.Trim(), CultureInfo.InvariantCulture)));
                return LedgerStore.Load(node);   // the module's OnLoad
            }
        }

        static int Count(SaveNode n, string key)
        {
            return n.Values.Count(v => v.Key == key);
        }

        [Fact, Trait("Feature", "F24")]
        public void F24_saving_and_loading_again_and_again_never_grows_the_node()
        {
            var ksp = new FakeKsp();
            var ledger = new Ledger();
            ledger.SetBalance("funds", 100);
            ledger.RecordBalance("funds", 90, 1.0, "r", "v", "b");
            ledger.UnknownValues.Add(new KeyValuePair<string, string>("future", "yes"));

            SaveNode node = ksp.Save(ledger);
            int values = node.Values.Count, scenes = ksp.TargetScenes.Count;
            string text = string.Join("|", node.Values.Select(v => v.Key + "=" + v.Value));
            for (int i = 0; i < 12; i++)
            {
                ledger = ksp.Load(node);
                node = ksp.Save(ledger);
                Assert.Equal(1, Count(node, "scene"));
                Assert.Equal(1, Count(node, "name"));
                Assert.Equal(values, node.Values.Count);
                Assert.Equal(scenes, ksp.TargetScenes.Count);
            }
            Assert.Equal(text, string.Join("|", node.Values.Select(v => v.Key + "=" + v.Value)));
            Assert.Equal(1, Count(node, "future"));   // what a newer Scribe wrote is still kept, once
        }

        [Fact, Trait("Feature", "F24")]
        public void F24_load_does_not_keep_the_name_and_scene_keys_of_KSP()
        {
            var node = new SaveNode();
            node.AddValue("name", "ScribeModule");
            node.AddValue("scene", "5, 7, 6, 8");
            node.AddValue("schema", "2");
            node.AddValue("cap", "5000");
            node.AddValue("name", "ScribeModule");       // what Scribe 0.1.1 wrote back
            node.AddValue("scene", "5, 7, 6, 8, 5, 7, 6, 8");
            node.AddValue("future", "yes");
            var l = LedgerStore.Load(node);
            var kept = Assert.Single(l.UnknownValues);
            Assert.Equal("future", kept.Key);
            var saved = new SaveNode();
            LedgerStore.Save(l, saved);
            Assert.DoesNotContain(saved.Values, v => v.Key == "name" || v.Key == "scene");
        }

        [Fact, Trait("Feature", "F24")]
        public void F24_distinct_in_place_keeps_the_first_of_each_in_order()
        {
            var l = new List<int> { 5, 7, 6, 8, 5, 7, 6, 8, 5 };
            Assert.Equal(5, LedgerStore.DistinctInPlace(l));
            Assert.Equal(new[] { 5, 7, 6, 8 }, l);
            Assert.Equal(0, LedgerStore.DistinctInPlace<int>(null));
        }
    }
}
