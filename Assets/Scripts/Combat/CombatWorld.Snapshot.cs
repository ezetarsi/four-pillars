using System;
using System.Collections.Generic;
using System.IO;
using FourPillars.Core;
using UnityEngine;

namespace FourPillars.Combat
{
    /// <summary>
    /// The state of the fight as bytes, for the PC that shows it without running it.
    /// Both worlds need the same units, in the same order, and the same balance.
    /// </summary>
    public sealed partial class CombatWorld
    {
        [Flags]
        private enum UnitFlags : byte { None = 0, Hidden = 1, Dead = 2, Moving = 4, Casting = 8 }

        [Flags]
        private enum EffectFlags : ushort
        {
            None = 0, Harmful = 1, Marks = 2, Reveals = 4, BlocksStealth = 8, Stealth = 16,
            ImmuneToDamage = 32, ImmuneToSpells = 64, ImmuneToControl = 128
        }

        /// <summary>Where a unit goes when the viewer must not know where it is.</summary>
        private static readonly Vector3 Nowhere = new Vector3(0f, -500f, 0f);
        private const byte NoIndex = 255;
        private const ushort LooseId = ushort.MaxValue;
        // A small difference with the clock of the server is corrected little by little.
        private const double ClockJump = 0.25, ClockCorrection = 0.1;

        private List<string> ids;
        private Dictionary<string, ushort> idIndex;

        /// <summary>It only shows what the server sends: a tick just moves the clock.</summary>
        public bool IsReplica { get; set; }

        /// <summary>What a player is allowed to know. Its own place is left out, because its PC decides it.</summary>
        public void Write(BinaryWriter writer, CombatUnit viewer)
        {
            writer.Write(Now);
            writer.Write(Tide);
            writer.Write(Truce);

            writer.Write((byte)zones.Count);
            foreach (Zone zone in zones)
            {
                WriteId(writer, zone.Id);
                writer.Write(IndexOf(zone.Owner));
                Write(writer, zone.Position);
                writer.Write(zone.Radius);
                writer.Write(zone.Duration);
                WriteTime(writer, zone.ArmedAt);
                WriteTime(writer, zone.EndsAt);
            }

            foreach (CombatUnit unit in units) WriteUnit(writer, unit, viewer);
        }

        /// <summary>Replaces the state of this world with the one another wrote for the same viewer.</summary>
        public void Read(BinaryReader reader, CombatUnit viewer)
        {
            double now = reader.ReadDouble();
            double off = now - Now;
            Now = System.Math.Abs(off) > ClockJump ? now : Now + off * ClockCorrection;
            Tide = reader.ReadSingle();
            Truce = reader.ReadBoolean();

            zones.Clear();
            for (int i = reader.ReadByte(); i > 0; i--)
            {
                string id = ReadId(reader);
                CombatUnit owner = UnitAt(reader.ReadByte());
                Vector3 position = ReadVector(reader);
                zones.Add(new Zone(id, owner, position, reader.ReadSingle(), reader.ReadSingle())
                {
                    ArmedAt = ReadTime(reader, now),
                    EndsAt = ReadTime(reader, now)
                });
            }

            foreach (CombatUnit unit in units) ReadUnit(reader, unit, viewer, now);
        }

        public void Write(BinaryWriter writer, in CombatEvent happened)
        {
            writer.Write((byte)happened.Type);
            writer.Write(IndexOf(happened.Source));
            writer.Write(IndexOf(happened.Target));
            WriteId(writer, happened.Id ?? "");
            writer.Write(happened.Amount);
            writer.Write(happened.Critical);
            writer.Write(happened.Periodic);
        }

        /// <summary>Tells everyone here about something that happened on the server.</summary>
        public void ReadEvent(BinaryReader reader)
        {
            var type = (CombatEventType)reader.ReadByte();
            CombatUnit source = UnitAt(reader.ReadByte()), target = UnitAt(reader.ReadByte());
            string id = ReadId(reader);
            Raise(type, source, target, id.Length == 0 ? null : id, reader.ReadSingle(), reader.ReadBoolean(), reader.ReadBoolean());
        }

        /// <summary>Place of a unit in the list, for messages. 255 is none.</summary>
        public byte IndexOf(CombatUnit unit)
        {
            int index = unit == null ? -1 : units.IndexOf(unit);
            return index < 0 ? NoIndex : (byte)index;
        }

        public CombatUnit UnitAt(byte index) => index < units.Count ? units[index] : null;

        private void TickReplica(float seconds)
        {
            Now += seconds;
            foreach (CombatUnit unit in units)
            {
                if (unit.IsMoving) unit.LastMovedAt = Now;
                if (unit.Target != null && !CanSee(unit, unit.Target)) unit.Target = null;
            }
        }

        private void WriteUnit(BinaryWriter writer, CombatUnit unit, CombatUnit viewer)
        {
            var flags = UnitFlags.None;
            if (!CanSee(viewer, unit)) flags |= UnitFlags.Hidden;
            if (unit.IsDead) flags |= UnitFlags.Dead;
            if (unit.IsMoving) flags |= UnitFlags.Moving;
            if (unit.Cast != null) flags |= UnitFlags.Casting;
            writer.Write((byte)flags);
            if ((flags & UnitFlags.Hidden) != 0) return;

            if (unit != viewer)
            {
                Write(writer, unit.Position);
                Write(writer, unit.Forward);
                writer.Write(IndexOf(unit.Target));
            }
            else WriteTimers(writer, unit);
            writer.Write(unit.Health);
            writer.Write(unit.Resource);
            writer.Write((byte)unit.ComboPoints);
            WriteTime(writer, unit.LastFightAt);
            if (unit.Cast != null)
            {
                WriteId(writer, unit.Cast.Ability.Id);
                writer.Write(IndexOf(unit.Cast.Use.Target));
                WriteTime(writer, unit.Cast.StartedAt);
                WriteTime(writer, unit.Cast.EndsAt);
            }
            writer.Write((byte)unit.effects.Count);
            foreach (Effect effect in unit.effects) WriteEffect(writer, effect);
        }

        private void ReadUnit(BinaryReader reader, CombatUnit unit, CombatUnit viewer, double now)
        {
            var flags = (UnitFlags)reader.ReadByte();
            unit.IsDead = (flags & UnitFlags.Dead) != 0;
            unit.effects.Clear();
            if ((flags & UnitFlags.Hidden) != 0)
            {
                unit.NetPosition = Nowhere;
                unit.Cast = null;
                unit.Target = null;
                // So nothing here can see it or target it either.
                unit.effects.Add(new Effect(RogueKit.Stealth, 1f) { Source = unit, Target = unit, Active = true, Stealth = true, StartedAt = now, EndsAt = now + 1f });
                return;
            }

            if (unit != viewer)
            {
                unit.NetPosition = ReadVector(reader);
                unit.NetForward = ReadVector(reader);
                unit.Target = UnitAt(reader.ReadByte());
                unit.IsMoving = (flags & UnitFlags.Moving) != 0;
            }
            else ReadTimers(reader, unit, now);
            unit.Health = reader.ReadSingle();
            unit.Resource = reader.ReadSingle();
            unit.ComboPoints = reader.ReadByte();
            unit.LastFightAt = ReadTime(reader, now);
            unit.Cast = null;
            if ((flags & UnitFlags.Casting) != 0)
            {
                string id = ReadId(reader);
                CombatUnit target = UnitAt(reader.ReadByte());
                double startedAt = ReadTime(reader, now), endsAt = ReadTime(reader, now);
                AbilityDefinition ability = unit.FindAbility(id);
                // Without it, the talents of that unit are still on their way.
                if (ability != null)
                    unit.Cast = new Cast { Use = new AbilityUse { World = this, Ability = ability, Caster = unit, Target = target }, StartedAt = startedAt, EndsAt = endsAt };
            }
            for (int i = reader.ReadByte(); i > 0; i--) unit.effects.Add(ReadEffect(reader, unit, now));
        }

        /// <summary>What only its player needs, to know what it can use.</summary>
        private void WriteTimers(BinaryWriter writer, CombatUnit unit)
        {
            WriteTime(writer, unit.globalCooldownEndsAt);
            for (int i = 0; i < unit.schoolLocks.Length; i++) WriteTime(writer, unit.schoolLocks[i]);
            int count = 0;
            foreach (double endsAt in unit.cooldowns.Values)
                if (endsAt > Now) count++;
            writer.Write((byte)count);
            foreach (KeyValuePair<string, double> cooldown in unit.cooldowns)
            {
                if (cooldown.Value <= Now) continue;
                WriteId(writer, cooldown.Key);
                WriteTime(writer, cooldown.Value);
            }
        }

        private void ReadTimers(BinaryReader reader, CombatUnit unit, double now)
        {
            unit.globalCooldownEndsAt = ReadTime(reader, now);
            for (int i = 0; i < unit.schoolLocks.Length; i++) unit.schoolLocks[i] = ReadTime(reader, now);
            unit.cooldowns.Clear();
            for (int i = reader.ReadByte(); i > 0; i--)
            {
                string id = ReadId(reader);
                unit.cooldowns[id] = ReadTime(reader, now);
            }
        }

        private void WriteEffect(BinaryWriter writer, Effect effect)
        {
            var flags = EffectFlags.None;
            if (effect.Harmful) flags |= EffectFlags.Harmful;
            if (effect.Marks) flags |= EffectFlags.Marks;
            if (effect.Reveals) flags |= EffectFlags.Reveals;
            if (effect.BlocksStealth) flags |= EffectFlags.BlocksStealth;
            if (effect.Stealth) flags |= EffectFlags.Stealth;
            if (effect.ImmuneToDamage) flags |= EffectFlags.ImmuneToDamage;
            if (effect.ImmuneToSpells) flags |= EffectFlags.ImmuneToSpells;
            if (effect.ImmuneToControl) flags |= EffectFlags.ImmuneToControl;

            WriteId(writer, effect.Id);
            writer.Write(IndexOf(effect.Source));
            writer.Write((ushort)flags);
            writer.Write((byte)effect.DispelType);
            writer.Write(effect.Control == null ? NoIndex : (byte)effect.Control);
            writer.Write(effect.Veil == null ? NoIndex : (byte)zones.IndexOf(effect.Veil));
            writer.Write(effect.Duration);
            WriteTime(writer, effect.StartedAt);
            WriteTime(writer, effect.EndsAt);
            // The numbers that change what its player sees or how it moves.
            writer.Write(effect.Slow);
            writer.Write(effect.SpeedBonus);
            writer.Write(effect.HasteBonus);
            writer.Write(effect.RangeBonus);
            writer.Write(effect.Absorb);
            writer.Write(effect.DamageBonus);
            writer.Write(effect.ConditionalTalentBonus);
            writer.Write(effect.DamageReduction);
        }

        private Effect ReadEffect(BinaryReader reader, CombatUnit target, double now)
        {
            string id = ReadId(reader);
            CombatUnit source = UnitAt(reader.ReadByte());
            var flags = (EffectFlags)reader.ReadUInt16();
            var dispelType = (DispelType)reader.ReadByte();
            byte control = reader.ReadByte(), veil = reader.ReadByte();
            return new Effect(id, reader.ReadSingle())
            {
                Source = source,
                Target = target,
                Active = true,
                Harmful = (flags & EffectFlags.Harmful) != 0,
                Marks = (flags & EffectFlags.Marks) != 0,
                Reveals = (flags & EffectFlags.Reveals) != 0,
                BlocksStealth = (flags & EffectFlags.BlocksStealth) != 0,
                Stealth = (flags & EffectFlags.Stealth) != 0,
                ImmuneToDamage = (flags & EffectFlags.ImmuneToDamage) != 0,
                ImmuneToSpells = (flags & EffectFlags.ImmuneToSpells) != 0,
                ImmuneToControl = (flags & EffectFlags.ImmuneToControl) != 0,
                DispelType = dispelType,
                Control = control == NoIndex ? (ControlCategory?)null : (ControlCategory)control,
                Veil = veil < zones.Count ? zones[veil] : null,
                StartedAt = ReadTime(reader, now),
                EndsAt = ReadTime(reader, now),
                Slow = reader.ReadSingle(),
                SpeedBonus = reader.ReadSingle(),
                HasteBonus = reader.ReadSingle(),
                RangeBonus = reader.ReadSingle(),
                Absorb = reader.ReadSingle(),
                DamageBonus = reader.ReadSingle(),
                ConditionalTalentBonus = reader.ReadSingle(),
                DamageReduction = reader.ReadSingle()
            };
        }

        // Relative to the clock, so four bytes are enough.
        private void WriteTime(BinaryWriter writer, double time) => writer.Write((float)(time - Now));
        private static double ReadTime(BinaryReader reader, double now) => now + reader.ReadSingle();

        private static void Write(BinaryWriter writer, Vector3 value)
        {
            writer.Write(value.x);
            writer.Write(value.y);
            writer.Write(value.z);
        }

        private static Vector3 ReadVector(BinaryReader reader) => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

        /// <summary>Keys of the balance travel as their place in it, and any other as text.</summary>
        private void WriteId(BinaryWriter writer, string id)
        {
            IndexIds();
            if (idIndex.TryGetValue(id, out ushort index))
            {
                writer.Write(index);
                return;
            }
            writer.Write(LooseId);
            writer.Write(id);
        }

        private string ReadId(BinaryReader reader)
        {
            IndexIds();
            ushort index = reader.ReadUInt16();
            return index == LooseId ? reader.ReadString() : ids[index];
        }

        private void IndexIds()
        {
            if (ids != null) return;
            ids = new List<string>();
            idIndex = new Dictionary<string, ushort>();
            foreach (AbilityData ability in balance.Abilities) AddId(ability.Id);
            foreach (TalentData talent in balance.Talents) AddId(talent.Id);
            AddId(CombatRules.AutoAttackId);
            AddId(CombatRules.BreakFreeId);
        }

        private void AddId(string id)
        {
            if (idIndex.ContainsKey(id)) return;
            idIndex[id] = (ushort)ids.Count;
            ids.Add(id);
        }
    }
}
