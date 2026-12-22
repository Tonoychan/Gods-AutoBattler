using System;
using UnityEngine;

/// <summary>The Myth Quiz window (event 34), opened from its card on the Live tab: today's question, then what was right and a
/// fact about the hero. The server knows the answer; the game only learns it after the player has chosen.</summary>
public class MythQuizScreen
{
    readonly MythQuizView v;
    readonly RewardTiles right, wrong, got;
    WorldServer.QuizState s;
    bool busy;
    float asked;

    public bool IsOpen => v.gameObject.activeSelf;

    public MythQuizScreen(RectTransform canvasRoot)
    {
        v = UnityEngine.Object.Instantiate(UiScreens.Instance.mythQuiz, canvasRoot, false);
        v.name = "MythQuiz";
        UiKit.Stretch((RectTransform)v.transform);
        right = new RewardTiles(v.rightTiles, v.tilePrefab, 84f);
        wrong = new RewardTiles(v.wrongTiles, v.tilePrefab, 84f);
        got = new RewardTiles(v.gotTiles, v.tilePrefab, 94f);
        v.close.onClick.AddListener(Close);
        v.done.onClick.AddListener(Close);
        for (int i = 0; i < v.answers.Length; i++)
        {
            int n = i;
            v.answers[i].button.onClick.AddListener(() => Answer(n));
        }
        v.tick = Tick;
        v.gameObject.SetActive(false);
    }

    public void Open()
    {
        v.gameObject.SetActive(true);
        v.transform.SetAsLastSibling();
        s = null;
        Fill("Asking the server...");
        Load();
    }

    public void Close()
    {
        if (!IsOpen) return;
        v.callout.Hide();
        v.gameObject.SetActive(false);
        LiveEvents.Refresh(true);   // the red dot follows
    }

    async void Load()
    {
        if (busy) return;
        busy = true;
        asked = Time.unscaledTime;
        try
        {
            var (reply, error) = await WorldServer.MythQuizAsync();
            if (v == null || !IsOpen) return;
            s = reply?.state;
            Fill(error);
        }
        finally { busy = false; }
    }

    async void Answer(int choice)
    {
        if (busy || s == null || s.answered) return;
        busy = true;
        try
        {
            var (reply, error) = await WorldServer.AnswerQuizAsync(choice);
            if (v == null) return;
            if (reply?.state == null) { v.callout.Say(error, (RectTransform)v.answers[choice].button.transform); return; }
            s = reply.state;
            Fill(null);
            LiveEvents.TakeRewards();
            LiveEvents.Refresh(true);
        }
        finally { busy = false; }
    }

    void Tick()
    {
        if (s == null) return;
        var next = new DateTime(WorldMarchMapper.Ticks(s.nextUtc), DateTimeKind.Utc);
        v.timer.text = v.next.text = "Next question in " + LiveEvents.Left(next);
        if (next <= LiveEvents.Now && Time.unscaledTime - asked > 2f) Load();
    }

    static string Letter(int i) => ((char)('A' + i)).ToString();

    void Fill(string message)
    {
        bool done = s != null && s.answered;
        v.questionPage.SetActive(!done);
        v.answerPage.SetActive(done);
        v.message.text = s == null ? message : "";
        v.question.transform.parent.gameObject.SetActive(s != null);
        v.prizes.SetActive(s != null);
        v.timer.transform.parent.gameObject.SetActive(s != null);
        for (int i = 0; i < v.answers.Length; i++)
        {
            v.answers[i].button.gameObject.SetActive(s != null);
            if (s == null) continue;
            v.answers[i].letter.text = Letter(i);
            v.answers[i].text.text = s.answers[i];
        }
        if (s == null) return;
        if (!done)
        {
            v.question.text = s.text;
            right.Show(WorldServer.EventRewardWire.Items(s.right));
            wrong.Show(WorldServer.EventRewardWire.Items(s.wrong));
        }
        else FillAnswer();
        Tick();
    }

    void FillAnswer()
    {
        bool won = s.choice == s.correct;
        v.verdict.text = won ? "Right!" : "Not quite";
        v.verdict.color = won ? v.rightText : v.wrongText;
        v.solution.letter.text = Letter(s.correct);
        v.solution.text.text = s.answers[s.correct];
        v.mine.button.gameObject.SetActive(!won);
        if (!won)
        {
            v.mine.letter.text = Letter(s.choice);
            v.mine.text.text = s.answers[s.choice];
        }
        v.fact.text = s.fact;
        var hero = GameCatalog.Instance != null ? GameCatalog.Instance.Hero(s.heroId) : null;
        v.heroArt.sprite = hero != null ? HeroMenuArt.Portrait(hero) : null;
        v.heroArt.enabled = v.heroArt.sprite != null;
        v.heroName.text = hero != null ? hero.displayName : "";
        got.Show(WorldServer.EventRewardWire.Items(won ? s.right : s.wrong));
    }
}
