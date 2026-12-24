using System.Collections.Generic;

/// <summary>
/// What an event's tab tells beside its card (user, 2026-12-24: no empty space): who takes part, how it works, what it pays.
/// The rules as built (Docs/Events.md); change them here when an event changes. Numbers the admin can change are left out.
/// </summary>
public static class EventInfo
{
    public class Info
    {
        public string who;          // "You alone", "Your alliance", "The whole kingdom"
        public string[] how;        // 3-5 short lines
        public string rewards;
    }

    static readonly Info Fallback = new Info
    {
        who = "You",
        how = new[] { "Open the event to see today's goal.", "Every point you score counts toward its chests.", "Rewards arrive by Mail if you forget to claim them." },
        rewards = "Chests, coins and event tokens.",
    };

    static readonly Dictionary<string, Info> ByType = new Dictionary<string, Info>
    {
        ["newPlayer"] = new Info { who = "You alone, in your first week", how = new[] {
            "A new set of tasks opens every day for seven days.",
            "Tasks count from day 1: you can catch up on missed days.",
            "Points from tasks open the chests along the bar.",
            "The last chest holds a hero (shards if you own them)." }, rewards = "Coins, gems, shards and a hero in the last chest." },
        ["mythQuiz"] = new Info { who = "You alone", how = new[] {
            "One question a day about the gods and heroes of the myths.",
            "You get one try: pick the answer you believe in.",
            "After your try you see the right answer and the story behind it.",
            "A new question comes every day at midnight (UTC)." }, rewards = "A reward for every right answer, and chests for the week." },
        ["mokshaPatam"] = new Info { who = "You alone", how = new[] {
            "Roll the dice and move around a board of 30 squares.",
            "Every square pays; a virtue carries you on to a better one.",
            "A vice sends you back and gives only a small gift.",
            "Dice come from daily quests and event chests, or tokens and gems.",
            "Passing Start pays the lap chest." }, rewards = "Square rewards, lap chests, and tokens for dice left over." },
        ["kuberasWheel"] = new Info { who = "You alone", how = new[] {
            "Spin Kubera's Wheel once a day for free.",
            "Every spin lands on a reward.",
            "Every few spins open a chest on the bar.",
            "Come back each day so you don't miss a free spin." }, rewards = "Coins, gems and shards from the wheel and its chests." },
        ["divinePath"] = new Info { who = "You alone", how = new[] {
            "A pass with a reward on every level, all month long.",
            "Claimed daily and weekly quests and event chests fill it.",
            "Every 100 points is a new level.",
            "Levels you forget to claim arrive by Mail." }, rewards = "A reward on every level, more on the Divine row." },
        ["tower"] = new Info { who = "You alone, always open", how = new[] {
            "Climb the tower one floor at a time.",
            "Every floor is a team of villains, stronger as you go up.",
            "Your best floor counts for the week's chests.",
            "Skills and research matter more the higher you climb." }, rewards = "Chests for floors reached, every week." },
        ["powerSurge"] = new Info { who = "You alone", how = new[] {
            "Each day another activity gives points.",
            "Build, summon, train or fight: watch which one counts today.",
            "Points open the chests on the bar.",
            "The best players of the event share the top rewards." }, rewards = "Chests along the bar and ranking rewards." },
        ["liftGovardhan"] = new Info { who = "The whole kingdom together", how = new[] {
            "Everyone in the kingdom fills one meter together.",
            "Your activities lift the hill a little higher.",
            "Every tier the kingdom reaches gives everyone a gift.",
            "Gifts arrive with a letter, up to 7 days after the end." }, rewards = "A gift for every tier the kingdom reaches." },
        ["bossRush"] = new Info { who = "You alone", how = new[] {
            "A new villain every day.",
            "Your campaign team fights it: deal all the damage you can.",
            "Your best damage counts for the chests and the ranking.",
            "Watch the fight back after it is done." }, rewards = "Chests for damage dealt and ranking rewards." },
        ["tandava"] = new Info { who = "You alone", how = new[] {
            "Win one fight as fast as you can.",
            "Your campaign team takes on Shiva's challenge.",
            "The fewer rounds you need, the better your rank.",
            "Try again to beat your own best time." }, rewards = "Chests and ranking rewards." },
        ["battleHonors"] = new Info { who = "You and your alliance", how = new[] {
            "Win fights on the World Map to earn points.",
            "Castles much weaker than you give only a quarter.",
            "Your points count for you and for your alliance's board.",
            "Both boards pay at the end." }, rewards = "Your own chests and your alliance's rewards." },
        ["asuraInvasion"] = new Info { who = "Your alliance", how = new[] {
            "Demon camps appear around your alliance for two hours.",
            "Small camps fall to one squad; big ones need a rally.",
            "The Demon Lord takes the whole alliance.",
            "Every camp cleared gives you and your alliance points." }, rewards = "Chests for points, and alliance ranking rewards." },
        ["treasureHunt"] = new Info { who = "You alone, on the World Map", how = new[] {
            "Dig sites appear on the World Map, more every event day.",
            "Send your Hamsa to scout one before you dig.",
            "A dig is a squad that stays at the site for 30 minutes.",
            "Some sites are guarded: win the fight to dig.",
            "Five digs a day." }, rewards = "Whatever each site holds: coins, gems, shards and relics." },
        ["allianceDuel"] = new Info { who = "Your alliance against another", how = new[] {
            "Your alliance is paired with one of the same strength.",
            "Each day has its own theme of activities that score.",
            "Win more days than the other alliance to win the week.",
            "Players who join today score from tomorrow." }, rewards = "Rewards for every day won, and for the week." },
        ["mirrorBrawl"] = new Info { who = "Everyone on the same ladder", how = new[] {
            "Everyone gets the same five heroes and skills this week.",
            "Set your team: it also defends you while you are away.",
            "A win takes rating from your opponent, a loss gives some.",
            "Opponents are picked from ratings near yours." }, rewards = "Chests for wins and rewards by rating." },
        ["kurukshetraDraft"] = new Info { who = "You alone", how = new[] {
            "Draft five heroes from the ones on offer.",
            "Fight run after run and win as often as you can.",
            "One free run a day; more cost event tokens.",
            "The more wins in a run, the bigger the prize." }, rewards = "A prize for every run, bigger the more you win." },
        ["relicLabyrinth"] = new Info { who = "You alone", how = new[] {
            "Three floors of rooms with a boss at the end of each.",
            "Pick your way: rooms can hold fights, gold or relics.",
            "Relics add up and make your heroes stronger for the run.",
            "Beat a floor's boss to reach the next one." }, rewards = "Floor rewards and the relics' gold." },
        ["samudraManthan"] = new Info { who = "Your alliance against another", how = new[] {
            "Sign up with your alliance in the first two days.",
            "Both alliances move onto a battlefield of their own.",
            "Hold temples and gather Amrit pots for points.",
            "The alliance with more points wins." }, rewards = "Chests for the winning side, and for everyone who joined." },
        ["summonFestival"] = new Info { who = "You alone", how = new[] {
            "One hero comes far more often at the Summon Shrine.",
            "A second banner opens at the Shrine's usual price.",
            "Summon enough times and the hero is yours for sure.",
            "Rewards wait at 10, 30, 60, 100 and 200 summons." }, rewards = "The festival hero, shards and summon milestones." },
        ["barbarianSiege"] = new Info { who = "Your alliance", how = new[] {
            "Sixty waves of barbarians march on every castle of your alliance.",
            "Your Castle Defence lineup fights each wave by itself.",
            "Waves get stronger as the siege goes on.",
            "Set your best defence before it starts." }, rewards = "Chests for waves held, and alliance rewards." },
        ["dragonFeast"] = new Info { who = "You alone", how = new[] {
            "A dragon lands on the World Map for one hour.",
            "You get five attacks; only your best one counts.",
            "Everyone gets a Mail 10 minutes before it starts.",
            "Your best damage decides your chests and rank." }, rewards = "Chests for damage and ranking rewards." },
        ["kingdomKnockout"] = new Info { who = "Everyone in the kingdom", how = new[] {
            "One team against another until only the champion is left.",
            "One fight decides each match; rounds are an hour apart.",
            "From the last 16, everyone can bet laurels on the winners.",
            "Teams and bets lock 10 minutes before each round." }, rewards = "Laurels, the champion's prize and bet winnings." },
        ["kingdomWar"] = new Info { who = "Your kingdom against another", how = new[] {
            "A week of kingdom against kingdom.",
            "Days 1 to 6 are scored by a different event each day.",
            "Day 7 is an all-out battle for the whole kingdom.",
            "All scores together decide the winner." }, rewards = "Rewards for everyone, and a blessing for the winning kingdom." },
    };

    public static Info Of(string type) => type != null && ByType.TryGetValue(type, out var i) ? i : Fallback;
}
