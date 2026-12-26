using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Serialization;

namespace QslPost
{
public sealed class SavedPosition
{
    public string Template, Key, Label;
    public RectangleF Area;
    public float PointSize;
}

public sealed class PrintPreferences
{
    public List<PrintProfile> Profiles = new List<PrintProfile>();
    public List<SavedPosition> Positions = new List<SavedPosition>();
}

public sealed partial class Repository
{
    static readonly XmlSerializer PreferenceSerializer = new XmlSerializer(typeof(PrintPreferences));
    PrintPreferences preferences = new PrintPreferences();
    public IEnumerable<PrintProfile> PrintProfiles
    {
        get {
            return preferences.Profiles.AsReadOnly();
        }
    }
    string PreferencePath
    {
        get {
            return Path.Combine(Folder, WorkspacePaths.PrintPreferences);
        }
    }

    static PrintPreferences ReadPreferences(string path)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
                                               MaxCharactersInDocument = 8388608 };
        using (var reader = XmlReader.Create(path, settings))
        {
            var loaded = (PrintPreferences)PreferenceSerializer.Deserialize(reader);
            if (loaded == null ||
                loaded.Profiles.Any(x => x == null || !Enum.IsDefined(typeof(PrintStock), x.Stock)) ||
                loaded.Positions.Any(x => x == null || String.IsNullOrEmpty(x.Template) ||
                                          String.IsNullOrEmpty(x.Key)))
                throw new InvalidOperationException("打印偏好文件格式无效。");
            return loaded;
        }
    }

    void LoadPreferences()
    {
        if (File.Exists(PreferencePath))
        {
            try
            {
                preferences = ReadPreferences(PreferencePath);
            }
            catch (InvalidOperationException)
            {
                // Preserve a damaged preference file for recovery without locking the ledger.
                var backup = PreferencePath + ".bak";
                if (File.Exists(backup))
                {
                    try
                    {
                        preferences = ReadPreferences(backup);
                    }
                    catch (InvalidOperationException)
                    {
                        preferences = new PrintPreferences();
                    }
                }
                File.Move(PreferencePath, PreferencePath + ".invalid-" + Guid.NewGuid().ToString("N"));
                WritePreferences(preferences);
            }
        }
        else if (Data.Settings.PrintProfiles.Count > 0)
            WritePreferences(new PrintPreferences { Profiles = Data.Settings.PrintProfiles });
        Data.Settings.PrintProfiles = new List<PrintProfile>();
    }

    void WritePreferences(PrintPreferences next)
    {
        string path = PreferencePath;
        string temp = path + ".new";
        using (var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            PreferenceSerializer.Serialize(output, next);
            output.Flush(true);
        }
        ReadPreferences(temp);
        if (File.Exists(path))
            File.Replace(temp, path, path + ".bak", true);
        else
            File.Move(temp, path);
        preferences = next;
    }

    internal void LoadPositions(FormTemplate template, DocumentContext context)
    {
        foreach (var face in new[] { template, template.Following }.Where(x => x != null))
        {
            var slots = preferences.Positions.Where(x => x.Template == face.Key)
                            .Select(x => new FormSlot { Key = x.Key, Label = x.Label, Area = x.Area,
                                                        PointSize = x.PointSize })
                            .ToList();
            if (slots.Count > 0 && !context.Placements.ContainsKey(face.Key))
                context.Placements.Add(face.Key, slots);
        }
    }

    public void SaveProfile(PrintProfile profile)
    {
        var old = preferences.Profiles.FirstOrDefault(x => x.Template == profile.Template);
        if (old != null && old.Printer == profile.Printer && old.Stock == profile.Stock &&
            old.Landscape == profile.Landscape && old.Width == profile.Width && old.Height == profile.Height &&
            old.OffsetX == profile.OffsetX && old.OffsetY == profile.OffsetY && old.Margin == profile.Margin &&
            old.Scale == profile.Scale)
            return;
        var profiles = preferences.Profiles.Where(x => x.Template != profile.Template).ToList();
        profiles.Add(profile);
        WritePreferences(new PrintPreferences { Profiles = profiles, Positions = preferences.Positions });
    }

    internal void SavePositions(DocumentContext context)
    {
        var positions = preferences.Positions.Where(x => !context.Placements.ContainsKey(x.Template)).ToList();
        foreach (var entry in context.Placements)
            foreach (var slot in entry.Value)
                positions.Add(new SavedPosition { Template = entry.Key, Key = slot.Key, Label = slot.Label,
                                                  Area = slot.Area, PointSize = slot.PointSize });
        WritePreferences(new PrintPreferences { Profiles = preferences.Profiles, Positions = positions });
    }
}
}
