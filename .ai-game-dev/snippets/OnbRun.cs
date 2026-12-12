using System.Text;
using System.Threading.Tasks;
using UnityEngine;

/// Test helper: taps through the tutorial (presses the overlay's catcher) until a step or a time limit; captures chosen steps.
public static class OnbRun
{
    public static async Task<string> Until(int stopStep, float seconds, string shotDir, params int[] shots)
    {
        var log = new StringBuilder();
        float end = Time.realtimeSinceStartup + seconds;
        int last = -1;
        while (Onboarding.Step < stopStep && Time.realtimeSinceStartup < end)
        {
            var pop = Object.FindFirstObjectByType<RewardsPopupView>();
            if (pop != null && pop.gameObject.activeInHierarchy)
            {
                await Task.Delay(2500);   // its tiles animate in
                UiTour.Shot($"{shotDir}rewards.jpg", 900, true);
                log.Append("[rewards popup closed]\n");
                pop.tapToClose.onClick.Invoke();
                await Task.Delay(800);
                continue;
            }
            var v = Object.FindFirstObjectByType<OnboardingView>();
            int step = Onboarding.Step;
            if (v == null || !v.gameObject.activeSelf || !v.catcher.gameObject.activeInHierarchy) { await Task.Delay(500); continue; }
            await Task.Delay(400);
            if (Onboarding.Step != step) continue;
            if (System.Array.IndexOf(shots, step) >= 0 && step != last) UiTour.Shot($"{shotDir}b{step:00}.jpg", 900, true);
            string t = v.text.text; t = System.Text.RegularExpressions.Regex.Replace(t, "<.*?>", "");
            log.Append($"{step} [{UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}] {t.Substring(0, System.Math.Min(60, t.Length))}\n");
            last = step;
            v.catcher.onClick.Invoke();
            await Task.Delay(step == 2 || step == 8 || step == 9 ? 6000 : 700);
        }
        log.Append($"-> step {Onboarding.Step} scene {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}");
        return log.ToString();
    }
}
