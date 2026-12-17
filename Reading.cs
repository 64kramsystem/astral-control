using System;
using System.Collections.Generic;
using System.Linq;

namespace AstralControl;

internal sealed class Reading
{
    public readonly string Fans = "Unavailable";
    public readonly string Cap = "Unavailable";
    public readonly decimal[] Amps;
    public readonly int[] Warnings = new int[6]; // -1 low, 0 normal, +1 high
    public readonly string Message;
    public readonly int Alerts;
    public readonly bool Loaded;

    public Reading(Gpu gpu, Settings settings)
    {
        var problems = new List<string>();
        try
        {
            gpu.SetCap(settings.Watts);
            Cap = $"{settings.Watts} W";
        }
        catch (Exception ex) { Alerts |= 1; problems.Add(ex.Message); }

        try { Fans = gpu.UpdateFans(settings); }
        catch (Exception ex) { Alerts |= 2; problems.Add(ex.Message); }

        var pins = gpu.ReadPins();
        Amps = pins.Amps;
        if (pins.Error != null) { Alerts |= 4; problems.Add(pins.Error); }
        else
        {
            Loaded = Amps.Sum() >= 25;
            for (int i = 0; i < Amps.Length; i++)
            {
                if (Amps[i] > settings.High) Warnings[i] = 1;
                if (Loaded && Amps[i] < settings.Low) Warnings[i] = -1;
                if (Warnings[i] > 0) Alerts |= 8 << i;
                if (Warnings[i] < 0) Alerts |= 512 << i;
            }
            if (Warnings.Contains(1))
                problems.Insert(0, $"High current: {Amps.Max():0.###} A exceeds {settings.High} A.");
            if (Warnings.Contains(-1))
                problems.Insert(0, $"Low current: {Amps.Min():0.###} A below {settings.Low} A.");
        }
        Message = string.Join(" ", problems);
    }
}
