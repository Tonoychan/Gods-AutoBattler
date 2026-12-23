/// <summary>The time events and the alliances' days and weeks go by: the real one, or (development) moved ahead to see the next day, week or
/// season. The game's own days follow it (Unity GameClock).</summary>
static class EventClock
{
    // shortcut: forgotten when the server restarts, like the forced starts of EventSchedule
    static TimeSpan ahead;
    public static DateTime Now => DateTime.UtcNow + ahead;
    public static int DaysAhead => (int)Math.Round(ahead.TotalDays);
    public static void Skip(int days) => ahead = days <= 0 ? TimeSpan.Zero : ahead + TimeSpan.FromDays(days);
}

/// <summary>Development only: what is needed to see a whole event in a few minutes (the debug menu's Events page).</summary>
sealed class EventCheats(GameDatabase db, PowerSurge surge, BossRush rush, Tandava trial, LiftGovardhan hill, TrimurtiTower tower, DivinePath pass, MythQuiz quiz, BattleHonors honors, AsuraInvasion invasion, BarbarianSiege siege, DragonFeast dragon, TreasureHunt hunt, AllianceDuel duel, MokshaPatam moksha, KuberasWheel wheel, MirrorBrawl brawl, KurukshetraDraft draft, RelicLabyrinth labyrinth, SamudraManthan manthan, SummonFestival festival, KingdomKnockout knockout, KingdomWar war)
{
    public static readonly string[] Rivals = ["Ravi", "Meera", "Arjun", "Kabir", "Isha", "Dev", "Anya", "Rohan", "Tara", "Vikram", "Leela", "Nikhil", "Priya", "Aarav", "Diya", "Kiran", "Uma", "Sahil", "Zoya", "Om"];

    static IEnumerable<EventRun> Running(DateTime now) => EventSchedule.Runs(now).Where(r => r.ActiveAt(now));

    /// <summary>Null when done, else why not.</summary>
    public string? Do(string playerId, string action)
    {
        var now = EventClock.Now;
        switch (action)
        {
            case "startAll":
                foreach (string id in EventSchedule.Ids()) EventSchedule.Force(id, "start", 7, now);
                return null;
            case "endAll":
                foreach (var run in Running(now).ToList())
                {
                    EventSchedule.Force(run.Id, "end", 0, now);
                    db.EndEventBoards(run.Key, now);
                    siege.Stop(run.Key, now);
                    knockout.Stop(run.Key, now);
                    db.EndMoksha(run.Key, now);
                    db.EndDrafts(run.Key, now);
                    db.EndDrafts(run.Key, now, GameDatabase.LabyrinthRuns);
                }
                db.EndEventBoards("asura_week@", now);   // the invasion's week of two event days
                return null;
            case "schedule":
                foreach (string id in EventSchedule.Ids()) EventSchedule.Force(id, "reset", 0, now);
                return null;
            case "nextDay": EventClock.Skip(1); return null;
            case "nextWeek": EventClock.Skip(7); return null;
            case "today": EventClock.Skip(0); return null;
            case "tries":
                db.ForgetActivity(playerId, BossRush.Type, now);
                db.ForgetActivity(playerId, MirrorBrawl.Type, now);
                draft.Debug(playerId, "again", now);
                labyrinth.Debug(playerId, "again", now);
                rush.ForgetTries(playerId, now);
                wheel.Debug(playerId, "again", now);
                quiz.Forget(playerId, now);
                hunt.Debug(playerId, "again", now);
                dragon.Debug(playerId, "again", now);
                return null;
            case "fill":
                surge.Debug(playerId, 4000, now);
                rush.Debug(playerId, 10000, now);
                trial.Debug(playerId, 3, now);
                hill.Debug(playerId, (int)Math.Min(int.MaxValue, hill.Left(now)), now);
                tower.Debug(playerId, 20, now);
                pass.Debug(playerId, 4300, now);
                honors.Debug(playerId, 1800, now);
                invasion.Debug(playerId, "points", now);
                siege.Debug(playerId, "held", now);
                dragon.Debug(playerId, "hit", now);
                knockout.Debug(playerId, "fill", now);
                war.Debug(playerId, "points", now);
                duel.Debug(playerId, 3000, now);
                moksha.Debug(playerId, 20, now);
                for (int i = 0; i < 5; i++) wheel.Debug(playerId, "spins", now);
                brawl.Debug(playerId, 25, now);
                draft.Debug(playerId, "finish", now);
                labyrinth.Debug(playerId, "finish", now);
                hunt.Debug(playerId, "finish", now);
                festival.Debug(playerId, "summons", now);
                foreach (string step in new[] { "start", "points", "finish" }) manthan.Debug(playerId, step, now);
                return null;
            case "rivals":
                foreach (var (key, mine, spread) in surge.Boards(playerId, now).Concat(rush.Boards(playerId, now)).Concat(trial.Boards(playerId, now)).Concat(honors.Boards(playerId, now)).Concat(invasion.Boards(playerId, now)).Concat(siege.Boards(playerId, now)).Concat(dragon.Boards(playerId, now)).Concat(brawl.Boards(playerId, now)))
                    foreach (string name in Rivals)
                        db.RaiseEventScore(key, EventBoards.Rival + name + (key.EndsWith(EventBoards.AllianceBoard) ? "'s Clan" : ""), spread(mine), now);
                return null;
            case "startOver": knockout.Debug(playerId, "forget", now); db.ForgetEvents(playerId, EventBoards.Rival); db.ForgetMoksha(playerId); db.ForgetBrawl(playerId); db.ForgetDraft(playerId); db.ForgetDraft(playerId, GameDatabase.LabyrinthRuns); db.ForgetDigs(playerId); db.ForgetWar(playerId); return null;
            default: return "unknown_action";
        }
    }
}
