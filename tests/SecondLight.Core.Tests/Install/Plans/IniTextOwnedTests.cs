using System.Text;
using SecondLight.Core.Install;
using SecondLight.Core.Install.Plans;
using SecondLight.Core.Tests.TestBeds;

namespace SecondLight.Core.Tests.Install.Plans;

/// <summary>One key of a config file the person owns set, and put back: the rest of the file byte for byte as it was.</summary>
[TestClass]
public sealed class IniTextOwnedTests
{
    private const string Key = GameFolders.RtxNeuralKey;

    [TestMethod]
    public void A_key_missing_from_a_file_without_sections_is_added_and_taken_back_out()
    {
        (string edited, ConfigEdit edit) = Set("rtx.enableRaytracing = True\nrtx.fallbackLightMode = 2\n", null, Key, "True");

        Assert.AreEqual($"rtx.enableRaytracing = True\nrtx.fallbackLightMode = 2\n{Key} = True\n", edited);
        Assert.AreEqual(new ConfigEdit("rtx.conf", null, Key, null, false, true, "True", true), edit);
        Assert.AreEqual("rtx.enableRaytracing = True\nrtx.fallbackLightMode = 2\n", Restored(edited, edit));
    }

    [TestMethod]
    public void A_file_without_a_final_newline_gets_one_before_the_line_and_loses_it_again()
    {
        (string edited, ConfigEdit edit) = Set("rtx.enableRaytracing = True\nrtx.fallbackLightMode = 2", null, Key, "True");

        Assert.AreEqual($"rtx.enableRaytracing = True\nrtx.fallbackLightMode = 2\n{Key} = True\n", edited);
        Assert.IsFalse(edit.EndedWithNewline);
        Assert.AreEqual("rtx.enableRaytracing = True\nrtx.fallbackLightMode = 2", Restored(edited, edit));
    }

    [TestMethod]
    public void A_key_there_is_replaced_in_place_with_its_spacing_and_its_line_put_back()
    {
        string before = $"; mod settings\r\nrtx.enableRaytracing = True\r\n  {Key}   =  False\r\nrtx.fallbackLightMode = 2\r\n";

        (string edited, ConfigEdit edit) = Set(before, null, Key, "True");

        Assert.AreEqual($"; mod settings\r\nrtx.enableRaytracing = True\r\n  {Key}   =  True\r\nrtx.fallbackLightMode = 2\r\n", edited);
        Assert.IsTrue(edit is { OriginalLine: $"  {Key}   =  False", KeyAdded: false, SectionAdded: false });
        Assert.AreEqual(before, Restored(edited, edit));
    }

    [TestMethod]
    public void Later_lines_for_the_key_are_dropped_and_come_back_where_they_stood()
    {
        string before = $"{Key} = False\na = 1\n{Key}=0\nb = 2\n{Key} = no";

        (string edited, ConfigEdit edit) = Set(before, null, Key, "True");

        Assert.AreEqual($"{Key} = True\na = 1\nb = 2\n", edited);
        CollectionAssert.AreEqual(new DroppedLine[] { new(2, $"{Key}=0", "\n"), new(4, $"{Key} = no", "") }, edit.DroppedLines.ToArray());
        Assert.AreEqual(before, Restored(edited, edit));
    }

    [TestMethod]
    public void A_key_is_added_to_its_section_and_a_missing_section_is_appended_then_both_go()
    {
        const string before = "[Main]\nSettingsVersion = 3\n\n[GPU]\nResolutionScale = 3\n\n[Audio]\nBackend = Cubeb\n";

        (string keyAdded, ConfigEdit inSection) = Set(before, "GPU", "Renderer", "D3D12");
        (string sectionAdded, ConfigEdit newSection) = Set(before, "Hacks", "Renderer", "D3D12");

        Assert.AreEqual("[Main]\nSettingsVersion = 3\n\n[GPU]\nResolutionScale = 3\nRenderer = D3D12\n\n[Audio]\nBackend = Cubeb\n", keyAdded);
        Assert.AreEqual(before + "[Hacks]\nRenderer = D3D12\n", sectionAdded);
        Assert.IsTrue(newSection is { SectionAdded: true, KeyAdded: true });
        Assert.AreEqual(before, Restored(keyAdded, inSection));
        Assert.AreEqual(before, Restored(sectionAdded, newSection));
    }

    [TestMethod]
    public void A_key_outside_any_section_is_looked_for_above_the_first_header_only()
    {
        (string edited, _) = Set("video_driver = \"gl\"\n[Other]\nvideo_driver = \"vulkan\"\n", null, "video_driver", "\"d3d11\"");

        Assert.AreEqual("video_driver = \"d3d11\"\n[Other]\nvideo_driver = \"vulkan\"\n", edited);
    }

    [TestMethod]
    public void A_key_already_holding_the_value_once_is_no_edit()
    {
        var text = IniText.ParseOwned(Encoding.UTF8.GetBytes($"{Key} = True\n"));

        Assert.IsNull(text.SetOwned("rtx.conf", null, Key, "True"));
    }

    [TestMethod]
    public void A_key_the_person_changed_since_or_removed_is_left_as_it_is()
    {
        ConfigEdit edit = new("rtx.conf", null, Key, $"{Key} = False", false, false, "True", true);

        var changed = IniText.ParseOwned(Encoding.UTF8.GetBytes($"{Key} = False\n"));
        var removed = IniText.ParseOwned(Encoding.UTF8.GetBytes("a = 1\n"));

        Assert.IsFalse(changed.Restore(edit));
        Assert.IsFalse(removed.Restore(edit));
    }

    [TestMethod]
    [DataRow("utf-8 with its mark")]
    [DataRow("utf-16")]
    [DataRow("latin-1")]
    public void The_mark_the_encoding_and_bytes_outside_UTF_8_survive_the_edit_and_its_undo(string kind)
    {
        byte[] before = kind switch
        {
            "utf-8 with its mark" => [0xEF, 0xBB, 0xBF, .. "a = 1\r\n"u8],
            "utf-16" => [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes("[GPU]\r\nRenderer = Vulkan\r\n")],
            _ => [.. "; calf"u8, 0xE9, .. "\r\n[GPU]\r\nRenderer = Vulkan\r\n"u8],
        };
        var text = IniText.ParseOwned(before);
        ConfigEdit edit = text.SetOwned("settings.ini", kind == "utf-8 with its mark" ? null : "GPU", "Renderer", "D3D12")!;
        byte[] edited = text.ToBytes();

        var back = IniText.ParseOwned(edited);
        Assert.IsTrue(back.Restore(edit));

        CollectionAssert.AreEqual(before, back.ToBytes());
        CollectionAssert.AreEqual(before[..2], edited[..2]);
    }

    [TestMethod]
    public void A_dropped_line_comes_back_with_its_own_line_ending()
    {
        string before = $"a = 1\r\n{Key} = False\r\n{Key} = Dup\n";
        (string edited, ConfigEdit edit) = Set(before, null, Key, "True");

        Assert.AreEqual($"a = 1\r\n{Key} = True\r\n", edited);
        Assert.AreEqual(before, Restored(edited, edit));
    }

    [TestMethod]
    public void Lines_the_person_appended_after_an_added_key_keep_the_final_newline_when_it_goes()
    {
        (string edited, ConfigEdit edit) = Set("a = 1", null, Key, "True");

        Assert.AreEqual("a = 1\nb = 2\n", Restored(edited + "b = 2\n", edit));
    }

    [TestMethod]
    public void A_key_replaced_in_place_never_takes_the_final_newline_away()
    {
        (string edited, ConfigEdit edit) = Set($"a = 1\n{Key} = False", null, Key, "True");

        Assert.AreEqual($"a = 1\n{Key} = False\nb = 2\n", Restored(edited + "\nb = 2\n", edit));
    }

    private static (string Edited, ConfigEdit Edit) Set(string before, string? section, string key, string value)
    {
        var text = IniText.ParseOwned(Encoding.UTF8.GetBytes(before));
        ConfigEdit edit = text.SetOwned("rtx.conf", section, key, value) ?? throw new AssertFailedException("nothing was edited");
        return (Encoding.UTF8.GetString(text.ToBytes()), edit);
    }

    private static string Restored(string edited, ConfigEdit edit)
    {
        var text = IniText.ParseOwned(Encoding.UTF8.GetBytes(edited));
        Assert.IsTrue(text.Restore(edit), "the key no longer held the value written");
        return Encoding.UTF8.GetString(text.ToBytes());
    }
}
