using NUnit.Framework;
using ProjectShift.Custom;
using ProjectShift.Stage;
using UnityEngine;

namespace ProjectShift.Tests
{
    /// <summary>
    /// Custom map slots: save / read / delete round trip, the best-clear rule, unreadable values, and the separation from the
    /// official stages' keys. Runs on a test-only key prefix so the player's own slots are never touched.
    /// </summary>
    public class CustomSlotsTests
    {
        private const string TestPrefix = "TestCustomSlot_";
        private const string OfficialKey = "Best_CustomSlotsTestStage";

        private CustomSlots slots;
        // A 2-row board: robot (0,0), exit (1,7), limit 5.
        private readonly string code = StageCode.Encode(new StageCodeData(new byte[] { 0b1111_0000, 0b0000_1111 }, new[] { 0 }, new[] { 15 },
            5, null, null, null, null, null, false));
        private readonly string otherCode = StageCode.Encode(new StageCodeData(new byte[] { 0b1111_0000, 0b0000_1111 }, new[] { 0 }, new[] { 15 },
            7, null, null, null, null, null, false));

        [SetUp]
        public void SetUp()
        {
            slots = new CustomSlots(TestPrefix);
            for (int i = 0; i < CustomSlots.SlotCount; i++)
            {
                slots.Delete(i);
            }
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < CustomSlots.SlotCount; i++)
            {
                slots.Delete(i);
            }

            PlayerPrefs.DeleteKey(OfficialKey);
        }

        [Test]
        public void Read_NothingSaved_IsEmpty()
        {
            Assert.AreEqual(CustomSlotState.Empty, slots.Read(0).State);
        }

        [Test]
        public void SaveThenRead_RoundTripsCodeParAndNoBest()
        {
            slots.Save(2, code, 4);

            SlotInfo info = slots.Read(2);
            Assert.AreEqual(CustomSlotState.Used, info.State);
            Assert.AreEqual(code, info.Code);
            Assert.AreEqual(4, info.Par);
            Assert.AreEqual(-1, info.Best);
            Assert.AreEqual(CustomSlotState.Empty, slots.Read(1).State, "other slots stay empty");
        }

        [Test]
        public void Delete_EmptiesTheSlotAndItsBest()
        {
            slots.Save(0, code, 4);
            slots.RecordClear(code, 4);

            slots.Delete(0);

            Assert.AreEqual(CustomSlotState.Empty, slots.Read(0).State);
            slots.Save(0, code, 4);
            Assert.AreEqual(-1, slots.Read(0).Best, "a deleted slot leaves no old best behind");
        }

        [Test]
        public void RecordClear_OnlyKeepsFewerShifts()
        {
            slots.Save(0, code, 4);

            Assert.IsTrue(slots.RecordClear(code, 6));
            Assert.AreEqual(6, slots.Read(0).Best, "the first clear is a record");
            Assert.IsTrue(slots.RecordClear(code, 5));
            Assert.AreEqual(5, slots.Read(0).Best);
            Assert.IsFalse(slots.RecordClear(code, 5), "an equal clear changes nothing");
            Assert.IsFalse(slots.RecordClear(code, 8), "a worse clear changes nothing");
            Assert.AreEqual(5, slots.Read(0).Best);
        }

        [Test]
        public void RecordClear_MapInNoSlot_LeavesNoRecord()
        {
            slots.Save(0, code, 4);

            Assert.IsFalse(slots.RecordClear(otherCode, 3));
            Assert.AreEqual(-1, slots.Read(0).Best);
        }

        [Test]
        public void RecordClear_UpdatesEverySlotHoldingTheMap()
        {
            slots.Save(0, code, 4);
            slots.Save(3, code, 4);

            slots.RecordClear(code, 5);

            Assert.AreEqual(5, slots.Read(0).Best);
            Assert.AreEqual(5, slots.Read(3).Best);
        }

        [Test]
        public void Save_SameCodeKeepsBest_DifferentCodeClearsIt()
        {
            slots.Save(0, code, 4);
            slots.RecordClear(code, 5);

            slots.Save(0, code, 4);
            Assert.AreEqual(5, slots.Read(0).Best, "saving the same map again keeps its record");

            slots.Save(0, otherCode, 4);
            Assert.AreEqual(-1, slots.Read(0).Best, "a different map starts without one");
        }

        [Test]
        public void Read_BrokenValues_AreUnreadableNotAnError()
        {
            PlayerPrefs.SetString(TestPrefix + "0_Code", "not a stage code");
            PlayerPrefs.SetInt(TestPrefix + "0_Par", 4);
            PlayerPrefs.SetString(TestPrefix + "1_Code", code);
            PlayerPrefs.SetInt(TestPrefix + "1_Par", 0);
            PlayerPrefs.SetString(TestPrefix + "2_Code", code);

            Assert.AreEqual(CustomSlotState.Unreadable, slots.Read(0).State, "a code that does not parse");
            Assert.AreEqual(CustomSlotState.Unreadable, slots.Read(1).State, "a par that is not a par");
            Assert.AreEqual(CustomSlotState.Unreadable, slots.Read(2).State, "a missing par");
            Assert.IsFalse(slots.RecordClear(code, 4), "an unreadable slot never takes a record");

            slots.Delete(0);
            Assert.AreEqual(CustomSlotState.Empty, slots.Read(0).State, "an unreadable slot can still be deleted");
            Assert.AreEqual(CustomSlotState.Unreadable, slots.Read(1).State, "only that slot is touched");
        }

        [Test]
        public void Save_OverAnUnreadableSlot_Repairs()
        {
            PlayerPrefs.SetString(TestPrefix + "0_Code", "garbage");

            slots.Save(0, code, 4);

            Assert.AreEqual(CustomSlotState.Used, slots.Read(0).State);
        }

        [Test]
        public void Slots_NeverTouchOfficialProgress()
        {
            PlayerPrefs.SetInt(OfficialKey, 7);
            int[] best = { 7, -1, -1 };
            int unlockedBefore = StageProgress.UnlockedFrom(best);

            slots.Save(0, code, 4);
            slots.RecordClear(code, 3);
            slots.Delete(0);

            Assert.AreEqual(7, PlayerPrefs.GetInt(OfficialKey, -1));
            Assert.AreEqual(-1, StageProgress.LoadBest("CustomSlotsTestUnusedStage"));
            Assert.AreEqual(unlockedBefore, StageProgress.UnlockedFrom(best));
        }

        [Test]
        public void DefaultKeyPrefix_IsNotTheOfficialBestPrefix()
        {
            // The game's own prefix must stay clear of "Best_<stage name>".
            Assert.IsFalse(CustomSlots.DefaultKeyPrefix.StartsWith("Best_"));
            Assert.IsFalse("Best_".StartsWith(CustomSlots.DefaultKeyPrefix));
        }
    }
}
