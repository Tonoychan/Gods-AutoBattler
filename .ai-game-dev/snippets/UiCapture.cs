using System.Threading.Tasks;
using UnityEngine;

/// <summary>Captures open screens for the design canvas: background shot without UI, then the UI tree (agent tooling).</summary>
public static class UiCapture
{
    public const string Dir = "C:/Users/tonoy/AppData/Local/Temp/claude/s/965985324864/scratchpad/uiexport";

    /// <summary>Waits for the screen's opening motion, then writes bg_name.jpg and json/name.json.</summary>
    public static async Task<string> Shoot(string name, int settleMs = 1600)
    {
        await Task.Delay(settleMs);
        UiExport.HideUi(true);
        await Task.Delay(200);
        UiTour.Shot(Dir + "/img/bg_" + name + ".jpg", 1800, true);
        UiExport.HideUi(false);
        await Task.Delay(120);
        return UiExport.Live(Dir, name, "bg_" + name + ".jpg");
    }

    /// <summary>Runs open, then shoots; a failure is reported and the tour goes on.</summary>
    public static async Task<string> Step(string name, System.Action open, int settleMs = 1600)
    {
        try
        {
            open();
            return await Shoot(name, settleMs);
        }
        catch (System.Exception e) { return "FAIL " + name + ": " + (e.InnerException ?? e).Message; }
    }

    public static object Town(string method, params object[] a)
    {
        var tc = Object.FindFirstObjectByType<TownController>();
        return UiTour.Inv(tc, method, a);
    }
}
