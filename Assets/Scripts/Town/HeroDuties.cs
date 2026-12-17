/// <summary>
/// Heroes away on Town duties (user decision 2026-12-17): training at the Gurukul or on a Tirtha Hall pilgrimage.
/// They can't fight campaign battles, march or defend on the World Map, or take the other duty until they're back.
/// shortcut: device-side only (both duties live in the device save); the World server doesn't check it yet.
/// </summary>
public static class HeroDuties
{
    /// <summary>Why the hero is busy ("Training at the Gurukul"...), or null when free.</summary>
    public static string Busy(string hero)
    {
        if (string.IsNullOrEmpty(hero)) return null;
        if (PlayerGurukul.Current.IsTraining(hero)) return "Training at the Gurukul";
        if (PlayerTirtha.Current.IsAway(hero)) return "On a pilgrimage";
        return null;
    }

    public static bool IsBusy(string hero) => Busy(hero) != null;
}
