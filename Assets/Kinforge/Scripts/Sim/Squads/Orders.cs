namespace Kinforge.Sim
{
    /// <summary>Applies the commander's queued orders at the start of a tick.</summary>
    public static class Orders
    {
        public static void Process(World w)
        {
            if (w.PendingOrders.Count == 0) return;
            var orders = w.PendingOrders.ToArray();
            w.PendingOrders.Clear();
            foreach (var o in orders) Apply(w, o);
        }

        private static void Apply(World w, PlayerOrder o)
        {
            switch (o.Type)
            {
                case OrderType.Recruit:
                case OrderType.UpgradeWarHall:
                case OrderType.CraftWeapons:
                case OrderType.CraftArmor:
                case OrderType.CraftSigil:
                case OrderType.CraftTool:
                case OrderType.RecallCores:
                case OrderType.TrainAbility:
                case OrderType.ForgetPath:
                case OrderType.SalvageItem:
                    w.Base?.HandleOrder(w, o);
                    return;
                case OrderType.TakeSpoils:
                {
                    var sq = o.Squads.Count > 0 ? w.FindSquad(o.Squads[0]) : (w.Squads.Count > 0 ? w.Squads[0] : null);
                    Spoils.Take(w, sq, w.FindRemains(o.TargetId), (SpoilsChoice)o.Arg);
                    return;
                }
                case OrderType.EquipItem:
                    EquipItem(w, w.FindUnitAny(o.Arg), o.TargetId);
                    return;
                case OrderType.UnequipItem:
                    UnequipItem(w, w.FindUnitAny(o.TargetId), (GearSlot)o.Arg);
                    return;
                case OrderType.Steer:
                    foreach (int id in o.Squads)
                    {
                        var sq = w.FindSquad(id);
                        if (sq == null || sq.Wiped) continue;
                        sq.SteerDir = o.Pos.ClampLength(1f);
                        sq.SteerAt = w.Time;
                    }
                    return;
                case OrderType.DebugDrill:
                    foreach (int id in o.Squads)
                    {
                        var sq = w.FindSquad(id);
                        if (sq != null) PlayerUnits.DebugDrill(w, sq, o.Arg);
                    }
                    return;
                case OrderType.LockInstinct:
                {
                    var u = w.FindUnitAny(o.TargetId);
                    if (u?.Instinct != null) u.Instinct.Locked = o.Arg != 0;
                    return;
                }
                case OrderType.ResetInstinct:
                {
                    var u = w.FindUnitAny(o.TargetId);
                    u?.Instinct?.ResetCommand(o.Command);
                    return;
                }
            }

            int index = 0;
            int count = o.Squads.Count;
            foreach (int id in o.Squads)
            {
                var sq = w.FindSquad(id);
                if (sq == null || sq.Wiped) continue;
                ApplyToSquad(w, sq, o, index++, count);
            }
        }

        private static void ApplyToSquad(World w, Squad sq, PlayerOrder o, int index, int count)
        {
            if (o.Type != OrderType.SetCommand && o.Type != OrderType.Garrison && sq.Garrisoned) SquadSystem.Ungarrison(w, sq);

            switch (o.Type)
            {
                case OrderType.Move:
                {
                    Vec2 pos = o.Pos;
                    if (count > 1)
                    {
                        // Several squads: spread them across the click point.
                        Vec2 dir = (o.Pos - sq.Centroid).Normalized;
                        if (dir == Vec2.Zero) dir = Vec2.Forward;
                        pos += dir.Right * ((index - (count - 1) * 0.5f) * 9f);
                    }
                    LeaveSpecialStances(sq);
                    sq.Task = SquadTask.Move;
                    sq.TaskPos = w.Nav.NearestWalkable(pos);
                    sq.Forced = sq.InCombat;
                    sq.FocusTargetId = 0;
                    SquadSystem.BeginTravel(w, sq);
                    break;
                }
                case OrderType.Attack:
                    LeaveSpecialStances(sq);
                    sq.Task = SquadTask.Attack;
                    sq.TaskTargetId = o.TargetId;
                    sq.FocusTargetId = o.TargetId;
                    sq.Forced = false;
                    SquadSystem.BeginTravel(w, sq);
                    break;
                case OrderType.Gather:
                    LeaveSpecialStances(sq);
                    sq.Task = SquadTask.Gather;
                    sq.TaskTargetId = o.TargetId;
                    sq.Forced = false;
                    SquadSystem.BeginTravel(w, sq);
                    break;
                case OrderType.ReturnToBase:
                    LeaveSpecialStances(sq);
                    sq.Task = SquadTask.Return;
                    sq.ResumeTask = SquadTask.Idle;
                    sq.Forced = sq.InCombat;
                    SquadSystem.BeginTravel(w, sq);
                    break;
                case OrderType.Garrison:
                    if (sq.Garrisoned) break;
                    LeaveSpecialStances(sq);
                    sq.Task = SquadTask.Garrison;
                    sq.Forced = sq.InCombat;
                    SquadSystem.BeginTravel(w, sq);
                    break;
                case OrderType.Recover:
                    LeaveSpecialStances(sq);
                    sq.Task = SquadTask.Recover;
                    sq.TaskTargetId = o.TargetId;
                    sq.Forced = false;
                    SquadSystem.BeginTravel(w, sq);
                    break;
                case OrderType.Stop:
                    LeaveSpecialStances(sq);
                    sq.Task = SquadTask.Idle;
                    sq.Anchor = sq.Centroid;
                    sq.Forced = false;
                    break;
                case OrderType.SetCommand:
                    SetStance(w, sq, o.Command);
                    break;
            }
        }

        /// <summary>At home the stash is in reach; in the field only the pack is.</summary>
        public static bool AtHome(World w, Squad sq) => sq != null && (sq.Garrisoned || (sq.ActiveCount > 0 && w.InBase(sq.Centroid)));

        private static void EquipItem(World w, Unit u, int itemId)
        {
            var sq = u?.Squad;
            if (sq == null || !u.IsPlayer || u.Life == LifeState.Dead) return;
            if (sq.InCombat)
            {
                w.Alert("No changing gear mid-fight.", 1);
                return;
            }
            bool home = AtHome(w, sq);
            var it = sq.Pack.Find(i => i.Id == itemId);
            var from = sq.Pack;
            if (it == null && home && w.Base != null)
            {
                it = w.Base.Stash.Find(i => i.Id == itemId);
                from = w.Base.Stash;
            }
            if (it == null)
            {
                w.Alert("That piece is in the stash at home.", 1);
                return;
            }
            if (!it.Fits(u))
            {
                w.Alert($"{it.Name} is {Items.RoleTag(it)} gear; {u.Name} is a {u.Def.Name}.", 1);
                return;
            }
            from.Remove(it);
            var old = PlayerUnits.Equip(u, it);
            if (old != null) (home && w.Base != null ? w.Base.Stash : sq.Pack).Add(old);
        }

        private static void UnequipItem(World w, Unit u, GearSlot slot)
        {
            var sq = u?.Squad;
            if (sq == null || u.Gear[(int)slot] == null) return;
            if (sq.InCombat)
            {
                w.Alert("No changing gear mid-fight.", 1);
                return;
            }
            bool home = AtHome(w, sq) && w.Base != null;
            if (!home && sq.Pack.Count >= Balance.PackSize)
            {
                w.Alert($"The pack is full ({Balance.PackSize} items).", 1);
                return;
            }
            var old = PlayerUnits.Unequip(u, slot);
            (home ? w.Base.Stash : sq.Pack).Add(old);
        }

        internal static void LeaveSpecialStances(Squad sq)
        {
            if (sq.Stance == CommandType.FallBack || sq.Stance == CommandType.Rest)
            {
                sq.Stance = sq.PrevStance == CommandType.FallBack || sq.PrevStance == CommandType.Rest ? CommandType.DefensiveFormation : sq.PrevStance;
            }
        }

        public static void SetStance(World w, Squad sq, CommandType cmd)
        {
            if (cmd == CommandType.Rest && sq.InCombat)
            {
                w.Alert($"{sq.Name} can't rest while in combat.", 1);
                return;
            }
            if (sq.Garrisoned && cmd != CommandType.Rest)
            {
                // Garrisoned squads keep their posture for when they come out.
                if (cmd != CommandType.FallBack) sq.Stance = cmd;
                return;
            }
            if (sq.Stance != CommandType.FallBack && sq.Stance != CommandType.Rest && sq.Stance != cmd) sq.PrevStance = sq.Stance;
            sq.Stance = cmd;
            sq.StanceSince = w.Time;
            switch (cmd)
            {
                case CommandType.FallBack:
                    sq.Task = SquadTask.FallBack;
                    sq.TaskPos = sq.RallyPoint;
                    sq.FocusTargetId = 0;
                    SquadSystem.BeginTravel(w, sq);
                    break;
                case CommandType.HoldPosition:
                case CommandType.Fortify:
                case CommandType.Rest:
                    if (sq.Task == SquadTask.Move || sq.Task == SquadTask.Idle || sq.Task == SquadTask.FallBack)
                    {
                        sq.Task = SquadTask.Idle;
                        sq.Anchor = sq.Centroid;
                        sq.CombatAnchor = sq.Anchor;
                    }
                    break;
            }
        }
    }
}
