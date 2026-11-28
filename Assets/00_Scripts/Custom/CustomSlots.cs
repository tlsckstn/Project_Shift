using UnityEngine;

namespace ProjectShift.Custom
{
    /// <summary>What a slot holds: nothing, a map that reads back, or saved values that do not.</summary>
    public enum CustomSlotState
    {
        Empty,
        Used,
        Unreadable
    }

    /// <summary>One slot as saved. Code, Par and Best only mean something while <see cref="State"/> is Used.</summary>
    public readonly struct SlotInfo
    {
        public SlotInfo(CustomSlotState state, string code, int par, int best)
        {
            State = state;
            Code = code;
            Par = par;
            Best = best;
        }

        /// <summary>Empty, Used, or Unreadable (a code that no longer parses, or a missing or bad par).</summary>
        public CustomSlotState State { get; }

        /// <summary>The stage code, HOURS included.</summary>
        public string Code { get; }

        /// <summary>The solver's par when the map was saved.</summary>
        public int Par { get; }

        /// <summary>Fewest shifts the map was cleared with; -1 when never cleared.</summary>
        public int Best { get; }
    }

    /// <summary>
    /// Saved custom maps: <see cref="SlotCount"/> slots, each with the stage code, its par and the best clear, in PlayerPrefs.
    /// Every key starts with its own prefix, never the official stages' "Best_", so custom play cannot touch official progress.
    /// A slot's best clear belongs to the code it was saved with: a different map in the same slot starts at no record.
    /// </summary>
    public class CustomSlots
    {
        /// <summary>Number of slots.</summary>
        public const int SlotCount = 5;

        /// <summary>Start of every PlayerPrefs key the game uses; distinct from the official stages' "Best_".</summary>
        public const string DefaultKeyPrefix = "CustomSlot_";

        private readonly string keyPrefix;

        /// <param name="keyPrefix">Start of every PlayerPrefs key; tests pass their own so they leave the player's slots alone.</param>
        public CustomSlots(string keyPrefix = DefaultKeyPrefix)
        {
            this.keyPrefix = keyPrefix;
        }

        /// <summary>Reads a slot. Never throws: a value that cannot be read gives <see cref="CustomSlotState.Unreadable"/>.</summary>
        public SlotInfo Read(int slot)
        {
            if (!PlayerPrefs.HasKey(CodeKey(slot)))
            {
                return new SlotInfo(CustomSlotState.Empty, null, 0, -1);
            }

            string code = PlayerPrefs.GetString(CodeKey(slot), string.Empty);
            int par = PlayerPrefs.GetInt(ParKey(slot), -1);
            if (par < 1 || !StageCode.TryParse(code, out _, out _))
            {
                return new SlotInfo(CustomSlotState.Unreadable, code, par, -1);
            }

            return new SlotInfo(CustomSlotState.Used, code, par, PlayerPrefs.GetInt(BestKey(slot), -1));
        }

        /// <summary>Writes a map into a slot. Saving the same code again keeps its best clear; a different code clears it.</summary>
        public void Save(int slot, string code, int par)
        {
            SlotInfo old = Read(slot);
            if (old.State != CustomSlotState.Used || old.Code != code)
            {
                PlayerPrefs.DeleteKey(BestKey(slot));
            }

            PlayerPrefs.SetString(CodeKey(slot), code);
            PlayerPrefs.SetInt(ParKey(slot), par);
            PlayerPrefs.Save();
        }

        /// <summary>Empties a slot, also one that cannot be read.</summary>
        public void Delete(int slot)
        {
            PlayerPrefs.DeleteKey(CodeKey(slot));
            PlayerPrefs.DeleteKey(ParKey(slot));
            PlayerPrefs.DeleteKey(BestKey(slot));
            PlayerPrefs.Save();
        }

        /// <summary>
        /// A cleared map's shifts: every slot holding exactly this code takes them as its best when they are fewer.
        /// Returns whether any slot changed. A map that is in no slot leaves no record.
        /// </summary>
        public bool RecordClear(string code, int shifts)
        {
            bool changed = false;
            for (int slot = 0; slot < SlotCount; slot++)
            {
                SlotInfo info = Read(slot);
                if (info.State == CustomSlotState.Used && info.Code == code && (info.Best < 0 || shifts < info.Best))
                {
                    PlayerPrefs.SetInt(BestKey(slot), shifts);
                    changed = true;
                }
            }

            if (changed)
            {
                PlayerPrefs.Save();
            }

            return changed;
        }

        private string CodeKey(int slot) => $"{keyPrefix}{slot}_Code";

        private string ParKey(int slot) => $"{keyPrefix}{slot}_Par";

        private string BestKey(int slot) => $"{keyPrefix}{slot}_Best";
    }
}
