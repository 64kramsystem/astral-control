using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using System.Xml.Serialization;

namespace AstralControl;

public sealed class Settings
{
    internal const string DefaultProfile = "5090 450W.xml";
    public string Profile = DefaultProfile;
    public int Watts = 450;
    public decimal Low = 0.1m;
    public decimal High = 9.2m;

    private (int Temp, int Speed)[] points;
    internal string Curve => string.Join("   ·   ", points.Select(p => $"{p.Temp}°C → {p.Speed}%"));
    private static readonly string FileName = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AstralControl", "settings.xml");

    private void Validate()
    {
        if (Watts < 400 || Watts > 600)
            throw new ArgumentException("Choose a power cap from 400 to 600 W.");
        if (Low < 0 || Low > 9.1m || High < 0.1m || Low >= High || High > 9.2m)
            throw new ArgumentException("Set the lower limit below the upper limit (maximum 9.2 A).");
    }

    internal void ReadProfile()
    {
        string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Profile);
        var fan = XDocument.Load(path).Descendants("FanService").FirstOrDefault();
        int count = (int?)fan?.Attribute("FanNodeCounts") ?? 0;
        if (count < 2 || count > 16)
            throw new ArgumentException("Choose an XML file with 2 to 16 FanService points.");

        points = new (int, int)[count];
        for (int i = 0; i < count; i++)
        {
            int temp = (int?)fan.Attribute("GPUTemp" + i) ?? 0;
            int speed = (int?)fan.Attribute("FanDuty" + i) ?? 0;
            if (temp < 45 || temp > 85 || speed < 30 || speed > 100)
                throw new ArgumentException("Use temperatures of 45–85 °C and fan speeds of 30–100%.");
            if (i > 0 && (temp <= points[i-1].Temp || speed < points[i-1].Speed))
                throw new ArgumentException("Temperatures must increase and fan speeds must not decrease.");
            points[i] = (temp, speed);
        }
        if (points[count-1].Speed != 100)
            throw new ArgumentException("The last point must reach 100% fan speed.");
    }

    // Zero means firmware control, never a manual request to stop the fans.
    internal int FanSpeed(int temperature)
    {
        if (temperature < 45) return 0;
        var previous = points[0];
        if (temperature <= previous.Temp) return previous.Speed;
        for (int i = 1; i < points.Length; i++)
        {
            var next = points[i];
            if (temperature <= next.Temp)
            {
                double fraction = (double)(temperature - previous.Temp) / (next.Temp - previous.Temp);
                return previous.Speed + (int)Math.Round(fraction * (next.Speed - previous.Speed));
            }
            previous = next;
        }
        return 100;
    }

    internal static Settings Load()
    {
        var settings = new Settings();
        if (File.Exists(FileName))
        {
            using var file = File.OpenRead(FileName);
            settings = (Settings)new XmlSerializer(typeof(Settings)).Deserialize(file);
        }
        settings.Validate();
        return settings;
    }

    internal void Save()
    {
        Validate();
        ReadProfile();
        Directory.CreateDirectory(Path.GetDirectoryName(FileName));
        string temp = FileName + ".tmp";
        using (var file = File.Create(temp))
            new XmlSerializer(typeof(Settings)).Serialize(file, this);
        if (File.Exists(FileName)) File.Replace(temp, FileName, null);
        else File.Move(temp, FileName);
    }
}
