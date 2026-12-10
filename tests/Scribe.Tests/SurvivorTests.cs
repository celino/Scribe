using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Scribe.Tests
{
    // Second round on the Stryker survivors (docs/MUTATION.md, 24 November): null arguments, the default number format,
    // a fold at exactly the cap, the 10 % extra, the widening of the buckets, the last two fold levels, `BodyAt(0)`,
    // the load of the SCRIBE node and the first facility message. Tests only; no change in the behaviour of the core.
    public class SurvivorTests
    {
        static Entry E(double ut, string type)
        {
            return new Entry { Ut = ut, Type = type, Reason = "x", Delta = 1, Balance = 5 };
        }

        // ---- null arguments become empty strings, never null ----

        [Fact]
        public void RecordBalance_null_reason_vessel_and_body_are_stored_as_empty_strings()
        {
            var l = new Ledger();
            l.SetBalance("funds", 100);
            var e = l.RecordBalance("funds", 90, 1.0, null, null, null);
            Assert.Equal("", e.Reason);
            Assert.Equal("", e.Vessel);
            Assert.Equal("", e.Body);
        }

        [Fact]
        public void RecordEvent_null_reason_vessel_body_and_text_are_stored_as_empty_strings()
        {
            var l = new Ledger();
            var e = l.RecordEvent("launch", null, 1.0, null, null, null);
            Assert.Equal("", e.Reason);
            Assert.Equal("", e.Vessel);
            Assert.Equal("", e.Body);
            Assert.Equal("", e.Text);
        }

        [Fact]
        public void RecordEvent_keeps_the_reason_vessel_body_and_text_it_is_given()
        {
            var e = new Ledger().RecordEvent("launch", "Launch", 1.0, "Ship", "Kerbin", "note");
            Assert.Equal("Launch", e.Reason);
            Assert.Equal("Ship", e.Vessel);
            Assert.Equal("Kerbin", e.Body);
            Assert.Equal("note", e.Text);
        }

        // ---- numbers keep every digit ("R" format) ----

        [Fact]
        public void A_double_that_needs_seventeen_digits_survives_the_round_trip()
        {
            var e = new Entry { Type = "funds", Reason = "x", Ut = 0.1 + 0.2, Delta = 0.1 + 0.2, Balance = 1.0 / 3.0 };
            var back = Ledger.FromText(Ledger.ToText(new[] { e })).Single();
            Assert.Equal(e.Ut, back.Ut);
            Assert.Equal(e.Delta, back.Delta);
            Assert.Equal(e.Balance, back.Balance);
        }

        // ---- Prune ----

        [Fact]
        public void Prune_with_exactly_Cap_entries_changes_nothing()
        {
            var l = new Ledger { Cap = 20 };
            for (int i = 0; i < 20; i++) l.Entries.Add(E(0, "launch"));
            l.Prune();
            Assert.Equal(20, l.Entries.Count);
            Assert.DoesNotContain(l.Entries, e => e.Reason == "summary");
        }

        [Fact]
        public void Prune_folds_the_excess_plus_ten_percent_of_the_cap()
        {
            // Cap 100, 101 entries of one day and type: 1 over + 10 extra = 11 folded into 1 summary, 90 stay: 91 entries
            var l = new Ledger { Cap = 100 };
            for (int i = 0; i < 101; i++) l.Add(E(0, "launch"));
            Assert.Equal(91, l.Entries.Count);
            Assert.Equal(11, l.Entries[0].Count);
            Assert.Equal("folded 11 entries", l.Entries[0].Text);
        }

        [Fact]
        public void Prune_widens_the_buckets_by_doubling_the_day()
        {
            // Cap 3, one entry on each of days 0..3: day buckets do not fit, 2-day buckets do: {0,1} and {2,3}
            var l = new Ledger { Cap = 3 };
            for (int d = 0; d < 4; d++) l.Add(E(d * ScribeInfo.KerbinDay, "launch"));
            Assert.Equal(2, l.Entries.Count);
            Assert.Equal(0.0, l.Entries[0].Ut);
            Assert.Equal(2, l.Entries[0].Count);
            Assert.Equal(2 * ScribeInfo.KerbinDay, l.Entries[1].Ut);
            Assert.Equal(2, l.Entries[1].Count);
        }

        [Fact]
        public void Prune_with_a_cap_of_one_ends_with_one_summary_that_has_lost_its_type()
        {
            var l = new Ledger { Cap = 1 };
            l.Add(E(0, "funds"));
            l.Add(E(0, "science"));
            l.Add(E(0, "launch"));
            var only = Assert.Single(l.Entries);
            Assert.Equal("summary", only.Type);
            Assert.Equal(3, only.Count);
        }

        [Fact]
        public void Prune_with_a_cap_of_one_and_days_apart_ends_with_one_entry_of_the_type_on_day_zero()
        {
            // 1e12 s apart: no bucket up to level 20 holds both days, so the days merge (level 40) and the type is kept
            var l = new Ledger { Cap = 1 };
            l.Add(E(1e12, "funds"));
            l.Add(E(3, "funds"));
            var only = Assert.Single(l.Entries);
            Assert.Equal("funds", only.Type);
            Assert.Equal(0.0, only.Ut);
            Assert.Equal(2, only.Count);
        }

        // ---- ScribeRules ----

        [Theory]
        [InlineData(0, "Kerbin")]
        [InlineData(1, "Mun")]
        [InlineData(-1, "")]
        [InlineData(2, "")]
        public void BodyAt_first_last_and_out_of_range(int index, string expected)
        {
            Assert.Equal(expected, ScribeRules.BodyAt(new[] { "Kerbin", "Mun" }, index));
        }

        [Fact]
        public void Facility_debounce_accepts_the_same_text_exactly_one_window_later()
        {
            var d = new FacilityDebounce();
            Assert.True(d.Accept("VAB level 2", 5f));
            Assert.False(d.Accept("VAB level 2", 5f + FacilityDebounce.Window - 0.01f));
            Assert.True(d.Accept("VAB level 2", 5f + FacilityDebounce.Window));   // exactly one window after the accepted one
        }

        [Fact]
        public void Facility_debounce_a_first_call_at_time_zero_is_not_a_repeat()
        {
            // nothing came before, even when the first text is null and the clock reads 0
            Assert.True(new FacilityDebounce().Accept(null, 0f));
        }

        // ---- LedgerStore.Load ----

        [Fact]
        public void Load_keeps_unknown_values_but_not_cap_or_schema()
        {
            var node = new SaveNode();
            node.AddValue("schema", "1");
            node.AddValue("cap", "50");
            node.AddValue("future", "yes");
            var l = LedgerStore.Load(node);
            Assert.Equal(50, l.Cap);
            var kept = Assert.Single(l.UnknownValues);
            Assert.Equal("future", kept.Key);
        }

        [Fact]
        public void Load_a_save_with_only_a_cap_keeps_nothing_unknown_besides_other_values()
        {
            var node = new SaveNode();
            node.AddValue("cap", "50");
            var l = LedgerStore.Load(node);
            Assert.Empty(l.UnknownValues);
            Assert.Equal(1, l.Schema);
        }

        // ---- text format: a line without a key ----

        [Fact]
        public void FromText_a_line_that_starts_with_the_separator_has_no_key_and_is_ignored()
        {
            var back = Ledger.FromText("ENTRY\ntype = launch\n = orphan\nEND\n").Single();
            Assert.Equal("launch", back.Type);
            Assert.Empty(back.Unknown);
        }
    }
}
