using System.Collections.Generic;
using System.Text;
using Kinforge.Sim;
using UnityEngine;

namespace Kinforge.Game
{
    /// <summary>
    /// The roguelike HUD: the spoils panel after a fight (loot, scrap or essence per mob) and the
    /// kin-band window with three tabs: Gear (five slots per Vhorn, the pack and the stash), War Hall
    /// (levels, paths, training) and Workshops (Cradle, Smelter, Salvage Bench).
    /// </summary>
    public sealed partial class Hud
    {
        private enum KinTab
        {
            Gear,
            WarHall,
            Workshops,
        }

        private bool _showKin;
        private KinTab _kinTab = KinTab.Gear;
        private int _spoilsRow;
        private readonly List<Remains> _spoils = new List<Remains>(16);
        private Vector2 _gearScroll;

        public void ToggleGear() => ToggleKin(KinTab.Gear);
        public void ToggleBase() => ToggleKin(KinTab.Workshops);

        private void ToggleKin(KinTab tab)
        {
            if (_showKin && _kinTab == tab) _showKin = false;
            else
            {
                _showKin = true;
                _kinTab = tab;
            }
        }

        public void OpenBase(BuildingKind k)
        {
            _showKin = true;
            _kinTab = k == BuildingKind.WarHall ? KinTab.WarHall : KinTab.Workshops;
        }

        /// <summary>Gamepad: the spoils panel takes A/X/Y and the d-pad while it is up.</summary>
        public bool SpoilsOpen => _spoils.Count > 0 && !_showKin && !_showHelp;

        public void SpoilsMove(int step)
        {
            if (_spoils.Count == 0) return;
            _spoilsRow = Mathf.Clamp(_spoilsRow + step, 0, _spoils.Count - 1);
        }

        public void SpoilsTake(SpoilsChoice choice)
        {
            if (_spoils.Count == 0) return;
            _spoilsRow = Mathf.Clamp(_spoilsRow, 0, _spoils.Count - 1);
            TakeSpoils(_spoils[_spoilsRow], choice);
        }

        private void TakeSpoils(Remains r, SpoilsChoice choice)
        {
            var sq = _g.Commands.Squad;
            if (sq == null) return;
            Wd.Issue(new PlayerOrder { Type = OrderType.TakeSpoils, TargetId = r.Id, Arg = (int)choice, Squads = { sq.Id } });
        }

        // =====================================================================================
        // Text helpers
        // =====================================================================================

        private static string TierHex(int tier) => tier >= 3 ? "ff8a3d" : tier == 2 ? "e0b070" : "b8b8b8";

        private const string ExceptionalHex = "f08cff";

        private static string ItemName(Item it) => $"<color=#{(it.Exceptional ? ExceptionalHex : TierHex(it.Tier))}>{it.Name}</color>";

        private static string ItemLine(Item it)
        {
            string who = it.AnyRole ? "any class" : Items.RoleTag(it);
            return $"{ItemName(it)} <size=10><color=#999999>{Items.SlotName(it.Slot)}, {who}, {Items.Material(it.Tier)}</color></size>";
        }

        private static string ItemTip(World w, Squad sq, Item it)
        {
            var sb = new StringBuilder();
            sb.Append($"<b>{ItemName(it)}</b>\n{Items.SlotName(it.Slot)} for {(it.AnyRole ? "any class" : Items.RoleTag(it))} ({Items.Material(it.Tier)}, tier {it.Tier})\n{Items.Describe(it)}");
            if (it.Exceptional) sb.Append($"\n<color=#{ExceptionalHex}>Exceptional: every number on it is {Balance.ExceptionalMul:0.#}x stronger.</color>");
            if (it.Path != PathId.None)
            {
                var p = ClassDefs.Path(it.Path);
                sb.Append($"\n<size=10>The affix only works for a Vhorn on the {p.Name} path ({p.Focus}).</size>");
            }
            if (sq != null)
            {
                foreach (var m in sq.Members)
                {
                    if (!it.Fits(m)) continue;
                    var cur = m.Gear[(int)it.Slot];
                    float gain = Items.Gain(m, it);
                    string verdict = gain > 0.5f ? "<color=#8fdc8f>upgrade</color>" : gain < -0.5f ? "<color=#ff8f80>worse</color>" : "about the same";
                    sb.Append($"\n{m.Name}: {verdict} over {(cur != null ? cur.Name : "nothing")}");
                }
            }
            return sb.ToString();
        }

        private static string ScrapText(LootEntry[] scrap)
        {
            var sb = new StringBuilder();
            foreach (var l in scrap)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(l.Amount).Append(' ').Append(Stockpile.Name(l.Kind));
            }
            return sb.Length > 0 ? sb.ToString() : "nothing";
        }

        private string _tipText;

        private void Tip(Rect r, string text)
        {
            if (text != null && r.Contains(Event.current.mousePosition)) _tipText = text;
        }

        private void DrawPanelTip()
        {
            if (_tipText == null) return;
            var m = Event.current.mousePosition;
            float width = 300;
            float height = _tooltip.CalcHeight(new GUIContent(_tipText), width);
            var p = new Vector2(m.x + 16, m.y + 12);
            if (p.x + width > W) p.x = m.x - width - 8;
            if (p.y + height > H) p.y = H - height - 4;
            GUI.Label(new Rect(p.x, p.y, width, height), _tipText, _tooltip);
            _tipText = null;
        }

        // =====================================================================================
        // Spoils panel
        // =====================================================================================

        private void DrawSpoils(World w)
        {
            var sq = _g.Commands.Squad;
            Spoils.Near(w, sq, _spoils);
            if (_spoils.Count == 0 || _showHelp) return;
            _spoilsRow = Mathf.Clamp(_spoilsRow, 0, _spoils.Count - 1);
            const int maxRows = 4;
            int rows = Mathf.Min(maxRows, _spoils.Count);
            float width = 660, lineH = 14;
            float RowH(Remains s) => 28 + lineH * Mathf.Max(0, s.Items.Count - 1);
            float listH = 0;
            for (int i = 0; i < rows; i++) listH += RowH(_spoils[i]);
            float h = 50 + listH + (_spoils.Count > maxRows ? 16 : 0);
            var r = Panel(new Rect(W / 2 - width / 2, H - 72 - 10 - h, width, h));
            float x = r.x + 10, y = r.y + 6;
            string count = _spoils.Count == 1 ? "a mob defeated" : $"{_spoils.Count} mobs defeated";
            GUI.Label(new Rect(x, y, 360, 18), $"<b>Spoils</b>  <size=10>{count}. One choice each: all its gear, all its scrap or all its essence.</size>", _small);
            string carried = $"pack {sq.Pack.Count}/{Balance.PackSize}   essence carried {sq.Essence:0}";
            GUI.Label(new Rect(x + 360, y + 1, 140, 18), $"<size=10>{carried}</size>", _tiny);
            if (_spoils.Count > 1)
            {
                if (GUI.Button(new Rect(r.xMax - 158, y - 1, 72, 18), "<size=10>all essence</size>", _button))
                    foreach (var s in _spoils) TakeSpoils(s, SpoilsChoice.Essence);
                if (GUI.Button(new Rect(r.xMax - 82, y - 1, 72, 18), "<size=10>all scrap</size>", _button))
                    foreach (var s in _spoils) TakeSpoils(s, SpoilsChoice.Scrap);
            }
            y += 22;
            GUI.Label(new Rect(x + 140, y, 250, 16), "<size=10><color=#999999>Loot (all its gear goes in the pack)</color></size>", _tiny);
            GUI.Label(new Rect(x + 402, y, 130, 16), "<size=10><color=#999999>Scrap (materials)</color></size>", _tiny);
            GUI.Label(new Rect(x + 538, y, 110, 16), "<size=10><color=#999999>Essence (training)</color></size>", _tiny);
            y += 16;
            bool pad = _g.Commands.UsingPad;
            for (int i = 0; i < rows; i++)
            {
                var s = _spoils[i];
                float rowH = RowH(s);
                var row = new Rect(r.x + 4, y, width - 8, rowH - 2);
                if (pad && i == _spoilsRow) Swatch(row, new Color(1f, 0.75f, 0.3f, 0.12f));
                string stars = s.Tier >= 4 ? " <color=#ff8a3d>(boss)</color>" : s.Tier >= 2 ? $" <color=#e0b070>(tier {s.Tier})</color>" : "";
                GUI.Label(new Rect(x, y + 2, 138, 18), $"{s.Name}{stars}", _tiny);
                GUI.Label(new Rect(x, y + 14, 138, 14), $"<size=9><color=#999999>{s.Bodies} bod{(s.Bodies == 1 ? "y" : "ies")}</color></size>", _tiny);

                // Loot: every piece the mob dropped, together.
                var lootR = new Rect(x + 138, y, 258, rowH - 4);
                if (s.Items.Count > 0)
                {
                    string block = Spoils.Block(w, sq, s, SpoilsChoice.Loot);
                    bool room = block == null;
                    var sb = new StringBuilder("<size=10>");
                    var tip = new StringBuilder();
                    for (int k = 0; k < s.Items.Count; k++)
                    {
                        var it = s.Items[k];
                        if (k > 0) { sb.Append('\n'); tip.Append("\n\n"); }
                        sb.Append(ItemName(it));
                        if (it.Path != PathId.None) sb.Append(" <color=#9fd0ff>(").Append(ClassDefs.Path(it.Path).Name).Append(")</color>");
                        sb.Append("  <color=#888888>").Append(it.AnyRole ? "any" : Items.RoleTag(it)).Append("</color>");
                        tip.Append(ItemTip(w, sq, it));
                    }
                    sb.Append("</size>");
                    if (GUI.Button(lootR, sb.ToString(), room ? _button : _buttonOff) && room)
                        TakeSpoils(s, SpoilsChoice.Loot);
                    Tip(lootR, tip + (room ? "" : $"\n<color=#ff8f80>Can't take it: {block}. Go home or drop something.</color>"));
                }
                else GUI.Label(new Rect(lootR.x + 6, y + 4, lootR.width, 18), "<size=10><color=#777777>no gear worth carrying</color></size>", _tiny);

                // Scrap
                var scrapR = new Rect(x + 400, y, 134, rowH - 4);
                if (GUI.Button(scrapR, $"<size=10>{ScrapText(s.Scrap)}</size>", _button)) TakeSpoils(s, SpoilsChoice.Scrap);
                Tip(scrapR, "Break the whole mob down: materials ride in the packs (they slow a loaded kin-band) until you get home.");

                // Essence
                var essR = new Rect(x + 538, y, 106, rowH - 4);
                string surge = s.Surge ? " <color=#f08cff>!</color>" : "";
                if (GUI.Button(essR, $"<size=10><color=#c8a8ff>+{s.Essence} essence</color>{surge}</size>", _button)) TakeSpoils(s, SpoilsChoice.Essence);
                Tip(essR, $"Absorb the whole mob: essence pays for training at the War Hall once you bank it at home, and restores {Balance.EssenceRestore:P0} mana and stamina to everyone now." +
                          (s.Surge ? "\n<color=#f08cff>A surge: this mob held twice the usual essence.</color>" : ""));
                y += rowH;
            }
            if (_spoils.Count > maxRows) GUI.Label(new Rect(x, y, 300, 16), $"<size=10>...and {_spoils.Count - maxRows} more nearby</size>", _tiny);
            if (pad) GUI.Label(new Rect(r.xMax - 280, r.yMax - 15, 272, 14), "<size=10>d-pad: pick   A loot   X scrap   Y essence</size>", _tinyRightFrame);
        }

        // =====================================================================================
        // Kin-band window
        // =====================================================================================

        private void DrawKinWindow(World w)
        {
            var sq = _g.Commands.Squad;
            var b = w.Base;
            if (sq == null || b == null) return;
            float width = Mathf.Min(W - 40, 820), height = Mathf.Min(H - 170, 560);
            var r = Panel(new Rect(W / 2 - width / 2, 80, width, height));
            float x = r.x + 12, y = r.y + 8;
            string[] tabs = { "Gear  [I]", "War Hall", "Workshops  [F2]" };
            for (int i = 0; i < tabs.Length; i++)
            {
                if (GUI.Button(new Rect(x + i * 136, y, 130, 22), tabs[i], (int)_kinTab == i ? _buttonOn : _button)) _kinTab = (KinTab)i;
            }
            GUI.Label(new Rect(x + 3 * 136 + 8, y + 3, 220, 18), $"<size=10>essence banked <b><color=#c8a8ff>{b.Essence:0}</color></b>   Esc closes</size>", _tiny);
            if (GUI.Button(new Rect(r.xMax - 30, r.y + 6, 22, 20), "x", _button)) _showKin = false;
            y += 30;
            var body = new Rect(x, y, width - 24, r.yMax - y - 8);
            switch (_kinTab)
            {
                case KinTab.Gear: DrawGearTab(w, sq, body); break;
                case KinTab.WarHall: DrawWarHallTab(w, sq, body); break;
                default: DrawWorkshopTab(w, body); break;
            }
            DrawPanelTip();
        }

        // ---- Gear ------------------------------------------------------------------------------

        private void DrawGearTab(World w, Squad sq, Rect body)
        {
            bool home = Orders.AtHome(w, sq);
            float x = body.x, y = body.y;
            GUI.Label(new Rect(x, y, body.width, 18), "<b>Equipped</b> <size=10>(click a piece to take it off; the kin can't change gear mid-fight)</size>", _small);
            y += 20;
            float nameW = 150, cellW = (body.width - nameW) / 5f;
            for (int s = 0; s < 5; s++) GUI.Label(new Rect(x + nameW + s * cellW, y, cellW, 16), $"<size=10><color=#999999>{Items.SlotName((GearSlot)s)}</color></size>", _tiny);
            y += 16;
            foreach (var m in sq.Members)
            {
                string path = m.Spec != PathId.None ? $" <color=#9fd0ff>{ClassDefs.Path(m.Spec).Name}</color>" : "";
                GUI.Label(new Rect(x, y + 2, nameW, 18), $"<b>{m.Name}</b> <size=10>{m.Def.Name} L{m.Level}{path}</size>", _tiny);
                for (int s = 0; s < 5; s++)
                {
                    var it = m.Gear[s];
                    var cell = new Rect(x + nameW + s * cellW, y, cellW - 4, 22);
                    if (it == null)
                    {
                        GUI.Label(new Rect(cell.x + 4, cell.y + 3, cell.width, 18), "<size=10><color=#666666>empty</color></size>", _tiny);
                        continue;
                    }
                    string label = $"<size=10>{ItemName(it)}{(it.Path != PathId.None ? (it.Path == m.Spec ? " <color=#9fd0ff>*</color>" : " <color=#777777>*</color>") : "")}</size>";
                    if (GUI.Button(cell, label, _button) && !sq.InCombat)
                        w.Issue(new PlayerOrder { Type = OrderType.UnequipItem, TargetId = m.Id, Arg = s });
                    Tip(cell, ItemTip(w, null, it) + "\n<size=10>Click to take it off (into the " + (home ? "stash" : "pack") + ").</size>");
                }
                y += 26;
            }

            // Bonds
            y += 4;
            GUI.Label(new Rect(x, y, body.width, 18), "<b>Bonds</b> <size=10>(two paths that feed each other give the whole kin-band a bonus)</size>", _small);
            y += 18;
            foreach (var bond in ClassDefs.Bonds)
            {
                bool on = sq.HasBond(bond.Bit);
                string pair = $"{ClassDefs.Path(bond.A).Name} + {ClassDefs.Path(bond.B).Name}";
                GUI.Label(new Rect(x + 6, y, body.width / 2 - 10, 15), on ? $"<color=#8fdc8f>{bond.Name}</color> <size=10>({pair})</size>" : $"<color=#777777>{bond.Name} ({pair})</color>", _tiny);
                GUI.Label(new Rect(x + body.width / 2, y, body.width / 2, 15), on ? $"<size=10>{bond.Text}</size>" : $"<size=10><color=#777777>{bond.Text}</color></size>", _tiny);
                y += 14;
            }

            // Pack and stash
            y += 6;
            var list = new List<(Item it, bool inPack)>();
            foreach (var it in sq.Pack) list.Add((it, true));
            if (home) foreach (var it in w.Base.Stash) list.Add((it, false));
            GUI.Label(new Rect(x, y, body.width, 18), home
                ? $"<b>Pack</b> {sq.Pack.Count}/{Balance.PackSize}  and  <b>Stash</b> {w.Base.Stash.Count}  <size=10>(at home: the pack empties into the stash)</size>"
                : $"<b>Pack</b> {sq.Pack.Count}/{Balance.PackSize}  <size=10>(the stash is at home; anything in the pack is lost if the kin-band is wiped)</size>", _small);
            y += 20;
            var view = new Rect(x, y, body.width, body.yMax - y);
            float contentH = Mathf.Max(view.height, list.Count * 24f);
            _gearScroll = GUI.BeginScrollView(view, _gearScroll, new Rect(0, 0, view.width - 18, contentH));
            float ly = 0;
            if (list.Count == 0) GUI.Label(new Rect(4, 2, view.width, 18), "<size=10><color=#888888>Nothing carried. Loot gear from the bodies you leave behind.</color></size>", _tiny);
            foreach (var (it, inPack) in list)
            {
                var row = new Rect(0, ly, view.width - 20, 22);
                GUI.Label(new Rect(4, ly + 3, 300, 18), (inPack ? "" : "<color=#888888>[stash]</color> ") + ItemLine(it), _tiny);
                Tip(new Rect(0, ly, 300, 22), ItemTip(w, sq, it));
                float bx = 310;
                foreach (var m in sq.Members)
                {
                    if (!it.Fits(m) || m.Life == LifeState.Dead) continue;
                    float gain = Items.Gain(m, it);
                    string tag = gain > 0.5f ? "<color=#8fdc8f>+</color>" : gain < -0.5f ? "<color=#ff8f80>-</color>" : "=";
                    var br = new Rect(bx, ly + 1, 78, 20);
                    if (GUI.Button(br, $"<size=10>wear: {m.Name} {tag}</size>", sq.InCombat ? _buttonOff : _button) && !sq.InCombat)
                        w.Issue(new PlayerOrder { Type = OrderType.EquipItem, TargetId = it.Id, Arg = m.Id });
                    bx += 82;
                    if (bx > view.width - 110) break;
                }
                if (!inPack)
                {
                    var sr = new Rect(view.width - 96, ly + 1, 74, 20);
                    if (GUI.Button(sr, "<size=10>salvage</size>", _button)) w.Issue(new PlayerOrder { Type = OrderType.SalvageItem, TargetId = it.Id });
                    Tip(sr, "Break it down for " + Items.SalvageValue(it));
                }
                ly += 24;
            }
            GUI.EndScrollView();
        }

        // ---- War Hall --------------------------------------------------------------------------

        private void DrawWarHallTab(World w, Squad sq, Rect body)
        {
            var b = w.Base;
            float x = body.x, y = body.y;
            GUI.Label(new Rect(x, y, body.width, 18), $"<b>War Hall</b> level {b.WarHallLevel}   <size=10>{b.HallStatus}</size>", _small);
            y += 18;
            GUI.Label(new Rect(x, y, body.width, 30),
                "<size=10>Vhorn level up in the field from kills. New abilities are trained here with essence, only while the kin-band is garrisoned at home [J]. " +
                $"A Vhorn's first path ability commits it to that path (unlearning costs {Balance.RespecEssence} essence). Rank II path abilities need level {Balance.Rank2Level} and War Hall level 2.</size>", _wrapTiny);
            y += 30;
            if (b.WarHallLevel < Balance.MaxWarHallLevel)
            {
                var cost = PlayerBase.WarHallCost[b.WarHallLevel];
                if (GUI.Button(new Rect(x, y, 200, 22), "Upgrade War Hall", w.Stock.Has(cost) ? _button : _buttonOff)) w.Issue(new PlayerOrder { Type = OrderType.UpgradeWarHall });
                GUI.Label(new Rect(x + 210, y + 3, body.width - 210, 18), CostText(w, cost) + "  <size=10>(teaches rank II path abilities)</size>", _tiny);
                y += 26;
            }
            y += 2;
            foreach (var m in sq.Members)
            {
                // Header: who, level and XP, path.
                string path = m.Spec != PathId.None ? $"<color=#9fd0ff>{ClassDefs.Path(m.Spec).Name}</color>" : "<color=#999999>no path yet</color>";
                GUI.Label(new Rect(x, y, 260, 18), $"<b>{m.Name}</b> <size=10>{m.Def.Name}</size>  level {m.Level}  {path}", _small);
                Bar(new Rect(x + 262, y + 7, 90, 5), m.LevelProgress, new Color(0.75f, 0.6f, 1f, 0.9f), new Color(0f, 0f, 0f, 0.5f));
                GUI.Label(new Rect(x + 356, y + 1, 90, 16), m.Level >= Balance.MaxLevel ? "<size=10>max level</size>" : $"<size=10>{m.Xp:0}/{m.XpToNext} XP</size>", _tiny);
                var known = new StringBuilder();
                foreach (var s in m.Abilities)
                {
                    if (known.Length > 0) known.Append(", ");
                    known.Append(s.Def.Name);
                }
                var kr = new Rect(x + 450, y + 1, body.width - 450, 16);
                GUI.Label(kr, $"<size=10><color=#aaaaaa>{known}</color></size>", _tiny);
                y += 18;

                // Training options.
                float bx = x + 10;
                foreach (var o in ClassDefs.Options(m))
                {
                    var def = AbilityDefs.Get(o.Ability);
                    string block = b.TrainBlock(w, m, o.Ability);
                    bool queued = b.IsTraining(m.Id, o.Ability);
                    string pathTag = o.Path != PathId.None ? $" <color=#9fd0ff>{ClassDefs.Path(o.Path).Name} {(o.Rank == 1 ? "I" : "II")}</color>" : "";
                    string label = queued ? $"<size=10>{def.Name}: training...</size>" : $"<size=10>{def.Name}{pathTag}  <color=#c8a8ff>{o.Essence}</color></size>";
                    var br = new Rect(bx, y, 200, 22);
                    if (GUI.Button(br, label, block == null && !queued ? _button : _buttonOff) && block == null && !queued)
                        w.Issue(new PlayerOrder { Type = OrderType.TrainAbility, TargetId = m.Id, Arg = (int)o.Ability });
                    string pathTip = o.Path != PathId.None ? $"\n<color=#9fd0ff>{ClassDefs.Path(o.Path).Name}</color>: {ClassDefs.Path(o.Path).Focus}. Passive: {ClassDefs.Path(o.Path).Passive}." : "";
                    Tip(br, $"<b>{def.Name}</b>{pathTag}\n{def.Blurb}{pathTip}\nLevel {o.Level}, {o.Essence} essence, {o.Seconds:0}s at the War Hall." + (block != null ? $"\n<color=#ff8f80>{block}</color>" : ""));
                    bx += 204;
                }
                if (m.Spec != PathId.None)
                {
                    var fr = new Rect(x + body.width - 96, y, 92, 22);
                    if (GUI.Button(fr, "<size=10>unlearn path</size>", _button)) w.Issue(new PlayerOrder { Type = OrderType.ForgetPath, TargetId = m.Id });
                    Tip(fr, $"Forget both {ClassDefs.Path(m.Spec).Name} abilities to pick a path again ({Balance.RespecEssence} essence, at home).");
                }
                if (bx == x + 10) GUI.Label(new Rect(bx, y + 3, 300, 18), "<size=10><color=#888888>fully trained</color></size>", _tiny);
                y += 28;
                if (y > body.yMax - 30) break;
            }
        }

        // ---- Workshops (the old base panel) ----------------------------------------------------

        private void DrawWorkshopTab(World w, Rect body)
        {
            var b = w.Base;
            float x = body.x, y = body.y, cw = body.width;
            int garrisons = b.GarrisonCount(w);
            GUI.Label(new Rect(x, y, cw, 30), garrisons > 0
                ? "<color=#8fdc8f>The kin-band is home</color>: wounds are closing, mana and stamina refill, and the War Hall, Smelter and Salvage Bench are running."
                : "<color=#ffb040>The kin-band is out.</color> Wounds only heal, and the War Hall and workshops only run, while it is garrisoned at home [J].", _wrapTiny);
            y += 32;

            // Kin Cradle
            GUI.Label(new Rect(x, y, cw, 18), $"<b>Kin Cradle</b>  {b.CradleStatus}", _small);
            y += 18;
            if (b.CradleQueue.Count > 0)
            {
                var names = new StringBuilder();
                foreach (int id in b.CradleQueue) names.Append(w.FindUnitAny(id)?.Name).Append(' ');
                GUI.Label(new Rect(x, y, cw, 16), $"Kin-cores waiting: {names}  (each regrowth: {CostText(w, PlayerBase.RegrowCost)}, or twice as slow without)", _tiny);
                y += 16;
            }
            if (w.Caches.Count > 0)
            {
                if (GUI.Button(new Rect(x, y, 200, 22), "Recall kin-cores now", _button)) w.Issue(new PlayerOrder { Type = OrderType.RecallCores });
                GUI.Label(new Rect(x + 210, y + 3, cw - 210, 18), $"only when no Vhorn is left standing (happens on its own after {Balance.WipeRecallSeconds:0} s)", _tiny);
                y += 26;
            }
            y += 6;

            // Smelter
            GUI.Label(new Rect(x, y, cw, 18), $"<b>Smelter</b>  {b.SmelterStatus}   <size=10>2 ferrite -> 1 alloy every {Balance.SmeltSeconds:0}s</size>", _small);
            y += 28;

            // Salvage Bench
            GUI.Label(new Rect(x, y, cw, 18), $"<b>Salvage Bench</b>  {b.BenchStatus}", _small);
            y += 20;
            var sq = _g.Commands.Squad;
            if (sq != null)
            {
                bool arms = PlayerBase.NeedsFerrite(sq, true);
                bool plate = PlayerBase.NeedsFerrite(sq, false);
                if (GUI.Button(new Rect(x, y, 190, 22), arms ? "Ferrite weapons for all" : "Weapons: all ferrite+", arms && w.Stock.Has(PlayerBase.WeaponsCost) ? _button : _buttonOff) && arms)
                    w.Issue(new PlayerOrder { Type = OrderType.CraftWeapons, TargetId = sq.Id });
                GUI.Label(new Rect(x + 198, y + 3, cw - 198, 18), CostText(w, PlayerBase.WeaponsCost) + "  <size=10>(anyone below ferrite; better loot stays on)</size>", _tiny);
                y += 25;
                if (GUI.Button(new Rect(x, y, 190, 22), plate ? "Ferrite armour for all" : "Armour: all ferrite+", plate && w.Stock.Has(PlayerBase.ArmorCost) ? _button : _buttonOff) && plate)
                    w.Issue(new PlayerOrder { Type = OrderType.CraftArmor, TargetId = sq.Id });
                GUI.Label(new Rect(x + 198, y + 3, cw - 198, 18), CostText(w, PlayerBase.ArmorCost) + "  <size=10>(head, chest and legs)</size>", _tiny);
                y += 25;
            }
            float tx = x;
            foreach (var k in new[] { ToolKind.Hammer, ToolKind.Shovel, ToolKind.FieldKit })
            {
                var tr = new Rect(tx, y, 150, 22);
                if (GUI.Button(tr, $"Scrap {ClassDefs.ToolName(k)}", w.Stock.Has(PlayerBase.ToolCost) ? _button : _buttonOff))
                    w.Issue(new PlayerOrder { Type = OrderType.CraftTool, Arg = (int)k });
                Tip(tr, $"A {ClassDefs.ToolName(k).ToLowerInvariant()} any Vhorn can carry: it {ClassDefs.ToolBlurb(k)}. Goes to the stash; put it on someone in the Gear tab.");
                tx += 156;
            }
            GUI.Label(new Rect(tx + 4, y + 3, cw - (tx - x), 18), CostText(w, PlayerBase.ToolCost), _tiny);
            y += 28;
            if (!b.SigilCrafted)
            {
                if (GUI.Button(new Rect(x, y, 190, 22), "Craft the Breach Sigil", w.Stock.Has(PlayerBase.SigilCost) ? _button : _buttonOff)) w.Issue(new PlayerOrder { Type = OrderType.CraftSigil });
                GUI.Label(new Rect(x + 198, y + 3, cw - 198, 18), CostText(w, PlayerBase.SigilCost) + "  (opens Breach Hold)", _tiny);
            }
            else GUI.Label(new Rect(x, y, cw, 18), "<color=#8fdc8f>Breach Sigil crafted: Breach Hold is open.</color>", _tiny);
        }
    }
}
