#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport.UWData;

namespace UWDataImport
{
    /// <summary>
    /// Reads the 3D models that the original has baked into UW.EXE (door frame, bridge,
    /// bench, chest, shrine/ankh, ...) and turns their bytecode into vertex/face lists.
    ///
    /// Based on the model interpreter of UW.EXE itself (handler disassembly of
    /// the jump table at seg051:2738; handler addresses below are seg004 offsets). The
    /// original runs a model as a small program with the data segment set to seg051:
    /// `lodsw; xchg ax,bx; jmp [bx+2738h]`. Vertex slots live at DS:1620 + 8 * i, and every
    /// vertex operand is already i * 8. Offsets of branch and skip targets are relative to the
    /// end of the operand word. Coordinates are plain model units (256 = one tile), word order
    /// X, Y, Z with Z = height.
    ///
    /// For a static mesh every branch is taken: sort nodes (06, 0C, 0E, 10) run both lists,
    /// the camera and register skips (14, 16, 58, 5E-68) do not skip, and a jump (48) right
    /// at the end of such a skipped region is the "else" part and runs as well - the original
    /// uses these pairs for faces seen from both sides. Rotations (BA and relatives) and the
    /// pivot shift (4A) are not applied; the runtime vectors v128 and v256 (built by the
    /// object renderer) count as zero, vertices built with v256 are marked as reaching up to
    /// the ceiling.
    ///
    /// The model offset table (64 words) is at file 0x4CCD0 (seg051:28A0); offsets are relative
    /// to seg051:2938 (file 0x4CD68). Like the colour records these offsets are verified
    /// against the GOG build only.
    ///
    /// BOTH GAMES: the offsets are the game's
    /// (UW3DModelLayout, IUWGameProfile.Models); the second game's program runs the same bytecode,
    /// read by the same interpreter here.
    /// </summary>
    public class UW3DModelImport
    {
        private const int ModelCount = UW3DModelLayout.ModelCount;
        private const int MaxCallDepth = 32;
        private const int MaxSteps = 200000;

        /// <summary>Slots of the runtime vectors v128 (portcullis opening) and v256 (ceiling),
        /// see opcode 8C.</summary>
        private const int RuntimeVector128 = 128;
        private const int RuntimeVector256 = 256;

        /// <summary>
        /// Colour opcodes (BC, D4) do not store a palette colour directly but the address of a
        /// colour register in the exe's data segment (DS). UW.EXE fills these registers before
        /// running a model's bytecode (seg032_2DCA_597, called for 3D models from
        /// RenderingObjects_seg032_2DCA_5): it emits "store word" opcodes that write the model's
        /// colours into register n at DS:[237C] - 18h + 2n, i.e. 0x2920 + 2n. So
        /// "(address - 0x2920) / 2" is the register number (UW3DModelLayout.ColorRegisterBase; the
        /// second game's 0x2680).
        /// </summary>
        private readonly int _colorRegisterBase;

        private readonly int _tableStart;

        private readonly int _codeBase;

        /// <summary>
        /// The per-model colour records in UW.EXE: DS:060A, 4 bytes per model (flags, then up
        /// to three palette indices; the number of colours is flags &amp; 7), 30 models. In the
        /// GOG build the data segment starts at file offset 0x5DCC0, so the table is at file
        /// 0x5E2CA (the object-to-model table at DS:0682 follows directly). Read at runtime, so
        /// no game data lives in the source.
        /// Flag bits beyond the count are not evaluated here: 0x08 ceiling vector, 0x10 object
        /// texture, 0x20 register 0 taken from a resource, 0x40 pitch in register 5,
        /// 0x80 animated colours (moongate). The second game's records are 5 bytes (the first
        /// texture and the texture count after the colours; UW3DModelLayout).
        /// </summary>

        /// <summary>Palette indices per model index, filled from UW.EXE by the constructor
        /// (see ColorRecordsStart). Empty for models without a colour record.</summary>
        private readonly byte[][] _modelColors = new byte[ModelCount][];

        private readonly byte[] _data;

        /// <summary>The first game's models from UW.EXE.</summary>
        public UW3DModelImport(string exePath)
            : this(exePath, UW3DModelLayout.Uw1)
        {
        }

        /// <summary>A game's models from its program, at its layout's offsets.</summary>
        public UW3DModelImport(string exePath, UW3DModelLayout layout)
        {
            _data = File.ReadAllBytes(exePath);
            _tableStart = layout.TableStart;
            _codeBase = layout.CodeBase;
            _colorRegisterBase = layout.ColorRegisterBase;
            _objectModelsStart = layout.ObjectModelsStart;

            for (int model = 0; model < ModelCount; model++)
            {
                int record = layout.ColorRecordsStart + (model * layout.ColorRecordSize);

                if (model >= layout.ColorRecordCount || record + layout.ColorRecordSize > _data.Length)
                {
                    _modelColors[model] = new byte[0];
                    continue;
                }

                int count = Math.Min(_data[record] & 7, layout.ColorRecordSize - 1);
                byte[] colors = new byte[count];
                Array.Copy(_data, record + 1, colors, 0, count);
                _modelColors[model] = colors;

                // The second game's record ends with the first texture and their count (rect_cols[3], [4]); flags 0x10 a
                // textured face (do_rect).
                if (layout.ColorRecordSize >= 5 && (_data[record] & 0x10) != 0 && _data[record + 4] > 0)
                    _modelTextures[model] = (_data[record + 3], _data[record + 4]);
            }
        }

        /// <summary>How many model slots the interpreter walks. Only about half of them carry
        /// geometry in uw1 (0x01 to 0x1C), the rest are empty - see Tools/UWSelfCheck.</summary>
        public const int Count = ModelCount;

        /// <summary>Model indices; the object-to-model table of UW.EXE (DS:0682, 32 words
        /// indexed by object id - 0x150) confirms the mapping used by UWObjectSpawner.</summary>
        public static class ModelIndex
        {
            public const int DoorFrame = 0x01;
            public const int Bridge = 0x02;
            public const int Bench = 0x03;
            public const int SmallBoulder = 0x05;
            public const int MediumBoulder = 0x06;
            public const int LargeBoulder = 0x07;
            /// <summary>The projectile model - a thin body along its own
            /// Y axis (17 vertices, 17 faces, extents 0.1 x 0.4 x 0.1). The colour table lists it as "arrow".</summary>
            public const int Arrow = 0x08;

            public const int Pillar = 0x0A;
            public const int Shrine = 0x0B;
            /// <summary>The portcullis grille (drawn by do_door, our own mesh - UWPortcullisLook takes its colour).</summary>
            public const int Portcullis = 0x0C;

            /// <summary>The door leaf (do_door's model 0xE): its one colour is the colour of the leaf's narrow sides, the
            /// textured face the door's picture (UnderworldExhumed DRAWOBJ.C rect_cols: 0xEC in the first game, 0x8F in
            /// the second).</summary>
            public const int DoorLeaf = 0x0E;
            public const int Gravestone = 0x13;
            public const int Moongate = 0x17;
            public const int Table = 0x18;
            public const int Chest = 0x19;
            public const int Nightstand = 0x1A;
            public const int Barrel = 0x1B;
            public const int Chair = 0x1C;
        }

        /// <summary>
        /// The first (for most models the only) colour of a model's UW.EXE colour record -
        /// for places that do not parse real model bytecode but still need the same
        /// original colour of a model (e.g. the hand-built door leaf, whose narrow
        /// sides should carry the same colour as the door frame model (01)).
        /// </summary>
        private readonly int _objectModelsStart;

        /// <summary>The textured models' first texture and texture count, by model (count 0: none).</summary>
        private readonly (int First, int Count)[] _modelTextures = new (int, int)[ModelCount];

        /// <summary>
        /// A MODEL'S OWN TEXTURE (do_rect, uw2 3d/DRAWOBJ.C:335): a model whose colour record has the texture flag draws
        /// its textured faces with TMOBJ.GR picture first + (the object's flags modulo the count) - the shelf's planks, the
        /// table's top, the chair's seat. The first game's records carry no textures; false there and for a model without.
        /// </summary>
        public bool TryGetModelTexture(int modelIndex, int objectFlags, out int tmObj)
        {
            tmObj = -1;

            if (modelIndex < 0 || modelIndex >= ModelCount || _modelTextures[modelIndex].Count <= 0)
                return false;

            tmObj = _modelTextures[modelIndex].First + (objectFlags % _modelTextures[modelIndex].Count);

            return true;
        }

        /// <summary>
        /// THE GAME'S OWN OBJECT-TO-MODEL TABLE (rect_sub, 3d/DRAWOBJ.C): the model the program draws for a 3D object
        /// type, items 0x150 to 0x16F, or -1 for none or another id. The first game's mapping lives in UWObjectSpawner and
        /// was checked against its table; the second game adds the bed, the large blackrock gem and the shelf (models
        /// 29 to 31), read here.
        /// </summary>
        public int GetObjectModel(int objectId)
        {
            int type = objectId - UW3DModelLayout.FirstObjectType;
            int at = _objectModelsStart + (type * 2);

            if (type < 0 || type >= UW3DModelLayout.ObjectTypeCount || at < 0 || at + 2 > _data.Length)
                return -1;

            int model = (short)ReadUInt16(at);

            return model >= 0 && model < ModelCount ? model : -1;
        }

        public byte GetPrimaryPaletteIndex(int modelIndex)
        {
            if (modelIndex < 0 || modelIndex >= ModelCount)
                return 0;

            byte[] table = _modelColors[modelIndex];

            return (table != null && table.Length > 0) ? table[0] : (byte)0;
        }

        /// <summary>A vertex slot's value at one point of the execution.</summary>
        private struct SlotValue
        {
            public int X;
            public int Y;
            public int Z;
            public bool Ceiling;
        }

        /// <summary>A face as recorded during execution, with slot snapshots.</summary>
        private sealed class RawFace
        {
            public readonly List<int> Keys = new List<int>();
            public List<UWVector2>? Uvs;
            public int TextureNumber = -1;
            public int ColorRegister;
            public int ShadeLevel;
            public bool IsGouraud;
            public List<UW3DModelSideTest>? SideTests;
        }

        /// <summary>Execution state of one model.</summary>
        private sealed class Machine
        {
            public readonly Dictionary<int, SlotValue> Slots = new Dictionary<int, SlotValue>();

            /// <summary>Distinct (slot, value) pairs in order of creation; faces refer to these.</summary>
            public readonly List<KeyValuePair<int, SlotValue>> Snapshots = new List<KeyValuePair<int, SlotValue>>();

            public readonly Dictionary<long, int> SnapshotIndex = new Dictionary<long, int>();

            public readonly List<RawFace> Faces = new List<RawFace>();

            public readonly Dictionary<int, byte> Shades = new Dictionary<int, byte>();

            /// <summary>Register of the flat colour (BC).</summary>
            public int ColorRegister;

            /// <summary>Shade level of the flat colour (BC, low byte of the second operand word).</summary>
            public int FlatShade;

            /// <summary>Register of the Gouraud base colour (D4) - a separate state in UW.EXE,
            /// BC does not change it.</summary>
            public int GouraudRegister;

            public bool Gouraud;
            public bool HaveCenter;
            public UWVector3 Center;
            public UWVector3 Extents;
            public int Steps;
            public bool Aborted;
            public readonly List<int> UnknownOpcodes = new List<int>();

            /// <summary>The back-face tests (58, 5E-68) whose regions are open now, outermost first - a face made now is
            /// drawn by the original only when all of them hold (UW3DModelFace.SideTests).</summary>
            public readonly List<UW3DModelSideTest> OpenSideTests = new List<UW3DModelSideTest>();
        }

        public UW3DModel? GetModel(int modelIndex)
        {
            if (modelIndex < 0 || modelIndex >= ModelCount)
                return null;

            ushort relOffset = ReadUInt16(_tableStart + (modelIndex * 2));

            if (relOffset == 0)
                return null;

            int start = _codeBase + relOffset;

            if (start < 0 || start + 2 > _data.Length)
                return null;

            Machine machine = new Machine();
            Run(machine, start, 0);

            return BuildModel(modelIndex, machine);
        }

        /// <summary>Runs one list until its END (opcode 00).</summary>
        private void Run(Machine machine, int pos, int depth)
        {
            if (depth > MaxCallDepth)
            {
                machine.Aborted = true;
                return;
            }

            // ends of the skipped regions (conditional skips) that are currently open
            List<int> openRegions = new List<int>();
            // the side test of each open region (null for the register skips 14 and 16), same order
            List<UW3DModelSideTest> openTests = new List<UW3DModelSideTest>();

            while (!machine.Aborted)
            {
                if (++machine.Steps > MaxSteps || pos + 2 > _data.Length)
                {
                    machine.Aborted = true;
                    return;
                }

                for (int at = openRegions.Count - 1; at >= 0; at--)
                    if (pos >= openRegions[at])
                    {
                        openRegions.RemoveAt(at);

                        if (openTests[at] != null)
                            machine.OpenSideTests.Remove(openTests[at]);

                        openTests.RemoveAt(at);
                    }

                int op = ReadUInt16(pos);
                int p = pos + 2;

                switch (op)
                {
                    case 0x00: // 27D8 END
                        foreach (UW3DModelSideTest test in openTests)
                            if (test != null)
                                machine.OpenSideTests.Remove(test);

                        return;

                    case 0x02: // 2B16 store word (address, value) - register setup
                    case 0x04:
                    case 0x0A:
                    case 0xBE: // 2B04 copy a word through a pointer
                        pos = p + 4;
                        break;

                    case 0x06: // 30AE sort node: three (normal, point) pairs, then list A and list B
                        Run(machine, Target(p + 12), depth + 1);
                        Run(machine, Target(p + 14), depth + 1);
                        pos = p + 16;
                        break;

                    case 0x0C: // 30F6 / 3133 / 3170 two-axis sort nodes
                    case 0x0E:
                    case 0x10:
                        Run(machine, Target(p + 8), depth + 1);
                        Run(machine, Target(p + 10), depth + 1);
                        pos = p + 12;
                        break;

                    case 0x6C:
                        Run(machine, Target(p + 4), depth + 1);
                        Run(machine, Target(p + 6), depth + 1);
                        pos = p + 8;
                        break;

                    case 0x12: // 3036 call a sub-list
                        Run(machine, Target(p), depth + 1);
                        pos = p + 2;
                        break;

                    case 0x50: // rotate by a constant angle and call (not applied)
                    case 0x70:
                    case 0x72:
                    case 0xBA: // 3C2B rotate by the angle in a register and call (doors)
                    case 0xC2:
                    case 0xC4:
                        Run(machine, Target(p + 2), depth + 1);
                        pos = p + 4;
                        break;

                    case 0x48: // 3B5A jump; at the end of a skipped region it jumps over the "else" part
                    {
                        int target = Target(p);
                        p += 2;
                        int last = openRegions.Count - 1;

                        if (last >= 0 && openRegions[last] == p)
                        {
                            openRegions[last] = target;

                            // the else part: drawn when the test fails, the eye behind the plane
                            if (openTests[last] != null)
                                openTests[last].Else = true;

                            pos = p;
                        }
                        else
                        {
                            pos = target;
                        }

                        break;
                    }

                    case 0x14: // 305A run if [address] > value, else skip
                    case 0x16: // 3047 run if [address] < value, else skip
                        openRegions.Add(p + 6 + ReadInt16(p));
                        {
                            UW3DModelSideTest register = new UW3DModelSideTest { Register = true, Address = ReadUInt16(p + 2), Value = ReadInt16(p + 4), RunIfGreater = op == 0x14 };

                            openTests.Add(register);
                            machine.OpenSideTests.Add(register);
                        }
                        pos = p + 6;
                        break;

                    case 0x64: // 3F7B / 3F92 / 3FA9 camera side skips (one axis: x, y, z)
                    case 0x66:
                    case 0x68:
                        openRegions.Add(p + 6 + ReadInt16(p));
                        OpenSideTest(machine, openTests, op == 0x64 ? 1 : 0, op == 0x66 ? 1 : 0, op == 0x68 ? 1 : 0, p + 2);
                        pos = p + 6;
                        break;

                    case 0x58: // 3FC0 skip a group facing away (three pairs)
                        openRegions.Add(p + 14 + ReadInt16(p));
                        OpenSideTest(machine, openTests, 1, 1, 1, p + 2);
                        pos = p + 14;
                        break;

                    case 0x5E: // 3F00 / 3F29 / 3F52 the same for two axes (no x, no y, no z)
                    case 0x60:
                    case 0x62:
                        openRegions.Add(p + 10 + ReadInt16(p));
                        OpenSideTest(machine, openTests, op == 0x5E ? 0 : 1, op == 0x60 ? 0 : 1, op == 0x62 ? 0 : 1, p + 2);
                        pos = p + 10;
                        break;

                    case 0x7A: // 2BFE define vertex x, y, z, slot
                    case 0x4C: // define a runtime vector the same way
                        SetSlot(machine, ReadUInt16(p + 6), ReadInt16(p), ReadInt16(p + 2), ReadInt16(p + 4), false);
                        pos = p + 8;
                        break;

                    case 0x82: // 2B3D define n consecutive vertices
                    {
                        int count = ReadUInt16(p);
                        int first = ReadUInt16(p + 2);

                        for (int at = 0; at < count; at++)
                        {
                            int q = p + 4 + (6 * at);
                            SetSlot(machine, first + (8 * at), ReadInt16(q), ReadInt16(q + 2), ReadInt16(q + 4), false);
                        }

                        pos = p + 4 + (6 * count);
                        break;
                    }

                    case 0xB6: // one vertex with byte coordinates (* 32)
                        SetSlot(machine, _data[p + 3] * 8, (sbyte)_data[p] * 32, (sbyte)_data[p + 1] * 32, (sbyte)_data[p + 2] * 32, false);
                        pos = p + 4;
                        break;

                    case 0xB8: // n vertices with byte coordinates
                    {
                        int count = _data[p];
                        int first = _data[p + 1] * 8;

                        for (int at = 0; at < count; at++)
                        {
                            int q = p + 2 + (3 * at);
                            SetSlot(machine, first + (8 * at), (sbyte)_data[q] * 32, (sbyte)_data[q + 1] * 32, (sbyte)_data[q + 2] * 32, false);
                        }

                        pos = p + 2 + (3 * count);
                        break;
                    }

                    case 0x86: // 3441 dst = src + d along X (alias 2A)
                    case 0x2A:
                    case 0x88: // 328B along Z (alias 1C)
                    case 0x1C:
                    case 0x8A: // 34E4 along Y (alias 2C)
                    case 0x2C:
                    {
                        SlotValue value = GetSlot(machine, ReadUInt16(p));
                        int delta = ReadInt16(p + 2);

                        if (op == 0x86 || op == 0x2A)
                            value.X += delta;
                        else if (op == 0x88 || op == 0x1C)
                            value.Z += delta;
                        else
                            value.Y += delta;

                        SetSlot(machine, ReadUInt16(p + 4), value.X, value.Y, value.Z, value.Ceiling);
                        pos = p + 6;
                        break;
                    }

                    case 0x90: // 358D / 352C / 35EE two-axis offsets xz / xy / yz
                    case 0x92:
                    case 0x94:
                    {
                        SlotValue value = GetSlot(machine, ReadUInt16(p + 4));
                        int delta1 = ReadInt16(p);
                        int delta2 = ReadInt16(p + 2);

                        if (op == 0x90)
                        {
                            value.X += delta1;
                            value.Z += delta2;
                        }
                        else if (op == 0x92)
                        {
                            value.X += delta1;
                            value.Y += delta2;
                        }
                        else
                        {
                            value.Y += delta1;
                            value.Z += delta2;
                        }

                        SetSlot(machine, ReadUInt16(p + 6), value.X, value.Y, value.Z, value.Ceiling);
                        pos = p + 8;
                        break;
                    }

                    case 0x26: // copy a vertex
                    {
                        SlotValue value = GetSlot(machine, ReadUInt16(p + 2));
                        SetSlot(machine, ReadUInt16(p), value.X, value.Y, value.Z, value.Ceiling);
                        pos = p + 4;
                        break;
                    }

                    case 0x8C: // 3BB1 dst = a + b (b is a runtime vector)
                    case 0xC6: // dst = a - b
                    {
                        SlotValue a = GetSlot(machine, ReadUInt16(p));
                        int bSlot = ReadUInt16(p + 2) / 8;
                        SlotValue b = bSlot == RuntimeVector128 || bSlot == RuntimeVector256 ? new SlotValue() : GetSlot(machine, bSlot * 8);
                        int sign = op == 0x8C ? 1 : -1;
                        bool ceiling = a.Ceiling || (op == 0x8C && bSlot == RuntimeVector256);

                        SetSlot(machine, ReadUInt16(p + 4), a.X + (sign * b.X), a.Y + (sign * b.Y), a.Z + (sign * b.Z), ceiling);
                        pos = p + 6;
                        break;
                    }

                    case 0x78: // 4494 cull box: centre slot, half extents x, z, y, skip
                    {
                        if (!machine.HaveCenter)
                        {
                            SlotValue center = GetSlot(machine, ReadUInt16(p));
                            machine.Center = new UWVector3(center.X / 256f, center.Z / 256f, center.Y / 256f);
                            machine.Extents = new UWVector3(2 * ReadInt16(p + 2) / 256f, 2 * ReadInt16(p + 4) / 256f, 2 * ReadInt16(p + 6) / 256f);
                            machine.HaveCenter = true;
                        }

                        pos = p + 10;
                        break;
                    }

                    case 0x84:
                        pos = p + 2 + (2 * ReadUInt16(p));
                        break;

                    case 0x7E: // 2E73 polygon with the current fill mode (alias 22)
                    case 0x22:
                    {
                        int count = ReadUInt16(p);
                        RawFace face = NewFace(machine);

                        for (int at = 0; at < count; at++)
                            face.Keys.Add(Snapshot(machine, ReadUInt16(p + 2 + (2 * at)) / 8));

                        machine.Faces.Add(face);
                        pos = p + 2 + (2 * count);
                        break;
                    }

                    case 0x2E: // palette colour
                        machine.Gouraud = false;
                        machine.FlatShade = 0;
                        pos = p + 2;
                        break;

                    case 0x5C: // register colour plus offset
                        machine.Gouraud = false;
                        machine.FlatShade = 0;
                        pos = p + 4;
                        break;

                    case 0xBC: // 7D9D flat colour from a register (address, shade level, add)
                        machine.ColorRegister = (ReadUInt16(p) - _colorRegisterBase) / 2;
                        machine.FlatShade = _data[p + 2];
                        machine.Gouraud = false;
                        pos = p + 4;
                        break;

                    case 0x44: // flat fill
                    case 0x40: // 3937 flat fill with another clip rectangle
                        machine.Gouraud = false;
                        pos = p;
                        break;

                    case 0xD6: // 38B9 Gouraud fill
                    case 0xD8:
                        machine.Gouraud = true;
                        pos = p;
                        break;

                    case 0xD4: // 2BC7 Gouraud base register and per-vertex shade bytes, padded to even
                    {
                        int count = ReadUInt16(p);
                        machine.GouraudRegister = (ReadUInt16(p + 2) - _colorRegisterBase) / 2;

                        for (int at = 0; at < count; at++)
                        {
                            int q = p + 4 + (3 * at);
                            machine.Shades[ReadUInt16(q) / 8] = _data[q + 2];
                        }

                        pos = p + 4 + (3 * count);

                        if (((pos - _codeBase) & 1) != 0)
                            pos++;

                        break;
                    }

                    case 0xA0: // 5CED textured quad (texture, four vertex bytes)
                    case 0xA2:
                    case 0xA4: // mirrored in u
                    case 0xA6:
                    {
                        RawFace face = NewFace(machine);
                        face.TextureNumber = ReadUInt16(p);
                        face.Uvs = new List<UWVector2>(4);
                        bool mirror = op == 0xA4 || op == 0xA6;

                        for (int at = 0; at < 4; at++)
                        {
                            face.Keys.Add(Snapshot(machine, _data[p + 2 + at]));
                            float u = (at == 1 || at == 2) ? 1f : 0f;
                            float v = (at >= 2) ? 1f : 0f;
                            face.Uvs.Add(new UWVector2(mirror ? 1f - u : u, v));
                        }

                        machine.Faces.Add(face);
                        pos = p + 6;
                        break;
                    }

                    case 0xA8: // 5C7E textured polygon (texture, n, n * (vertex, u, v))
                    case 0xAA:
                    {
                        RawFace face = NewFace(machine);
                        face.TextureNumber = ReadUInt16(p);
                        pos = ReadTexturedVertices(machine, face, p + 2);
                        break;
                    }

                    case 0xB4: // 5C5E / 5C6A textured polygon with the renderer's current texture
                    case 0xCE:
                        pos = ReadTexturedVertices(machine, NewFace(machine), p);
                        break;

                    // The second game's do_compact_map (UW2.EXE seg004:3DA2; Underworld Exhumed
                    // 3d/TMAPOPS.ASM): the textured quad of A0 without its texture word - the
                    // renderer's current texture, which do_rect sets from the object for a model
                    // with a textured face (model 0x0A). UW.EXE's models do not use it.
                    case 0xD2:
                    {
                        RawFace face = NewFace(machine);
                        face.Uvs = new List<UWVector2>(4);

                        for (int at = 0; at < 4; at++)
                        {
                            face.Keys.Add(Snapshot(machine, _data[p + at]));
                            face.Uvs.Add(new UWVector2((at == 1 || at == 2) ? 1f : 0f, (at >= 2) ? 1f : 0f));
                        }

                        machine.Faces.Add(face);
                        pos = p + 4;
                        break;
                    }

                    case 0xB2: // select the current texture slot
                        pos = p + 2;
                        break;

                    case 0x4A: // 3B6E pivot shift (not applied)
                        pos = p + 6;
                        break;

                    default:
                        machine.UnknownOpcodes.Add(op);
                        machine.Aborted = true;
                        return;
                }
            }
        }

        /// <summary>n, then n * (vertex word, u word, v word); u and v as fractions of 65535.</summary>
        private int ReadTexturedVertices(Machine machine, RawFace face, int pos)
        {
            int count = ReadUInt16(pos);
            face.Uvs = new List<UWVector2>(count);

            for (int at = 0; at < count; at++)
            {
                int q = pos + 2 + (6 * at);
                face.Keys.Add(Snapshot(machine, ReadUInt16(q) / 8));
                face.Uvs.Add(new UWVector2(ReadUInt16(q + 2) / 65535f, ReadUInt16(q + 4) / 65535f));
            }

            machine.Faces.Add(face);
            return pos + 2 + (6 * count);
        }

        private static RawFace NewFace(Machine machine)
        {
            return new RawFace
            {
                ColorRegister = machine.Gouraud ? machine.GouraudRegister : machine.ColorRegister,
                ShadeLevel = machine.Gouraud ? 0 : machine.FlatShade,
                IsGouraud = machine.Gouraud,
                SideTests = machine.OpenSideTests.Count > 0 ? new List<UW3DModelSideTest>(machine.OpenSideTests) : null
            };
        }

        /// <summary>A back-face test's region opens: its (n, p) pairs for the axes it has, read from at in the order
        /// x, y, z (an axis it lacks counts zero).</summary>
        private void OpenSideTest(Machine machine, List<UW3DModelSideTest> tests, int hasX, int hasY, int hasZ, int at)
        {
            UW3DModelSideTest test = new UW3DModelSideTest();
            int readAt = at;

            if (hasX != 0) { test.NX = ReadInt16(readAt); test.PX = ReadInt16(readAt + 2); readAt += 4; }
            if (hasY != 0) { test.NY = ReadInt16(readAt); test.PY = ReadInt16(readAt + 2); readAt += 4; }
            if (hasZ != 0) { test.NZ = ReadInt16(readAt); test.PZ = ReadInt16(readAt + 2); }

            tests.Add(test);
            machine.OpenSideTests.Add(test);
        }

        private static SlotValue GetSlot(Machine machine, int operand)
        {
            SlotValue value;
            return machine.Slots.TryGetValue(operand / 8, out value) ? value : new SlotValue();
        }

        private static void SetSlot(Machine machine, int operand, int x, int y, int z, bool ceiling)
        {
            int slot = operand / 8;
            machine.Slots[slot] = new SlotValue { X = x, Y = y, Z = z, Ceiling = ceiling };

            // every definition is kept as a snapshot, so that vertices nobody draws still exist
            Snapshot(machine, slot);
        }

        /// <summary>Index of the (slot, current value) pair, created on first use.</summary>
        private static int Snapshot(Machine machine, int slot)
        {
            SlotValue value;

            if (!machine.Slots.TryGetValue(slot, out value))
                value = new SlotValue();

            long key = ((long)slot << 50) ^ ((long)(value.X & 0xFFFF) << 34) ^ ((long)(value.Y & 0xFFFF) << 18)
                ^ ((long)(value.Z & 0xFFFF) << 2) ^ (value.Ceiling ? 1L : 0L);

            int index;

            if (!machine.SnapshotIndex.TryGetValue(key, out index))
            {
                index = machine.Snapshots.Count;
                machine.Snapshots.Add(new KeyValuePair<int, SlotValue>(slot, value));
                machine.SnapshotIndex[key] = index;
            }

            return index;
        }

        /// <summary>
        /// Builds the result: vertices in the order of their slot numbers (a slot with several
        /// values keeps them in the order of creation; unreferenced earlier values of a slot
        /// are dropped), positions in tiles (256 units = 1), faces with their colours from the
        /// model's colour record.
        /// </summary>
        private UW3DModel BuildModel(int modelIndex, Machine machine)
        {
            UW3DModel model = new UW3DModel();
            model.Center = machine.Center;
            model.Extents = machine.Extents;
            model.UnknownNodeIds.AddRange(machine.UnknownOpcodes);

            // which snapshots are used: referenced by a face, or the final value of their slot
            bool[] used = new bool[machine.Snapshots.Count];

            foreach (RawFace face in machine.Faces)
                foreach (int key in face.Keys)
                    used[key] = true;

            foreach (KeyValuePair<int, SlotValue> slot in machine.Slots)
                used[Snapshot(machine, slot.Key)] = true;

            List<int> order = new List<int>();

            for (int at = 0; at < used.Length; at++)
                if (at < machine.Snapshots.Count && used[at])
                    order.Add(at);

            // stable order by slot number (List.Sort is not stable, so compare the index too)
            order.Sort((a, b) =>
            {
                int bySlot = machine.Snapshots[a].Key.CompareTo(machine.Snapshots[b].Key);
                return bySlot != 0 ? bySlot : a.CompareTo(b);
            });

            Dictionary<int, int> dense = new Dictionary<int, int>();

            foreach (int key in order)
            {
                KeyValuePair<int, SlotValue> snapshot = machine.Snapshots[key];
                int index = model.Vertices.Count;
                dense[key] = index;
                model.Vertices.Add(new UWVector3(snapshot.Value.X / 256f, snapshot.Value.Y / 256f, snapshot.Value.Z / 256f));

                if (snapshot.Value.Ceiling)
                    model.CeilingVertexIndices.Add(index);

                byte shade;

                if (machine.Shades.TryGetValue(snapshot.Key, out shade))
                    model.VertexDarkValues[index] = shade;
            }

            foreach (RawFace raw in machine.Faces)
            {
                UW3DModelFace face = new UW3DModelFace
                {
                    Uvs = raw.Uvs,
                    TextureNumber = raw.TextureNumber,
                    IsGouraud = raw.IsGouraud,
                    ShadeLevel = raw.ShadeLevel,
                    ColorRegister = raw.ColorRegister,
                    ColorIndex = ResolveSlotColor(modelIndex, raw.ColorRegister),
                    AltColorIndex = ResolveSlotColor(modelIndex, raw.ColorRegister + 1),
                    SideTests = raw.SideTests
                };

                foreach (int key in raw.Keys)
                    face.VertexIndices.Add(dense[key]);

                model.Faces.Add(face);
            }

            // Corners on another face's edge go into that edge (UW3DModelLayering.CloseTJunctions).
            UWData.UW3DModelLayering.CloseTJunctions(model);

            return model;
        }

        /// <summary>Palette index of a colour register of the model's colour record, with
        /// modulo wrap-around (also for register + 1 at the end of the record).
        /// Gouraud faces (D6) carry the outline/edge colour darkened via LIGHT.DAT
        /// (register + 1, AltColorIndex), all other faces the base colour - confirmed on the
        /// barrel and, with the record order from UW.EXE, on the chest (register 0 = brown body
        /// on the Gouraud faces, register 1 = dark outline).</summary>
        private byte ResolveSlotColor(int modelIndex, int register)
        {
            if (modelIndex < 0 || modelIndex >= ModelCount)
                return 0;

            byte[] table = _modelColors[modelIndex];

            if (table == null || table.Length == 0)
                return 0;

            int index = ((register % table.Length) + table.Length) % table.Length;
            return table[index];
        }

        private int Target(int operand)
        {
            return operand + 2 + ReadInt16(operand);
        }

        private ushort ReadUInt16(int pos)
        {
            return pos >= 0 && pos + 1 < _data.Length ? (ushort)(_data[pos] | (_data[pos + 1] << 8)) : (ushort)0;
        }

        private short ReadInt16(int pos)
        {
            return (short)ReadUInt16(pos);
        }
    }
}
