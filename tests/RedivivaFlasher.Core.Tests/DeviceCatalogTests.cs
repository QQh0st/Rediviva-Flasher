// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using RedivivaFlasher.Core.Devices;

namespace RedivivaFlasher.Core.Tests;

public class DeviceCatalogTests
{
    [Fact]
    public void Catalog_lists_eight_models_and_fourteen_device_trees()
    {
        var catalog = Load();

        Assert.Equal(8, catalog.Models.Count);

        var dtbs = catalog.Models.SelectMany(model => model.Panels).Select(panel => panel.Dtb).ToList();
        Assert.Equal(14, dtbs.Count);
        Assert.Equal(14, dtbs.Distinct().Count());
        Assert.All(catalog.Models, model => Assert.True(model.Verified));
        Assert.All(catalog.Models.SelectMany(model => model.Panels), panel => Assert.True(panel.Verified));
    }

    [Fact]
    public void Indistinguishable_pairs_point_at_each_other()
    {
        var catalog = Load();

        Assert.Equal("rg35xx-h", catalog.Find("rg35xx-pro")!.PairWith);
        Assert.Equal("rg35xx-pro", catalog.Find("rg35xx-h")!.PairWith);
        Assert.Equal("rg40xx-v", catalog.Find("rg40xx-h")!.PairWith);
        Assert.Equal("rg40xx-h", catalog.Find("rg40xx-v")!.PairWith);
        Assert.Equal("rg28xx", catalog.Find("rg35xx-plus")!.PairWith);
        Assert.Equal("rg35xx-plus", catalog.Find("rg28xx")!.PairWith);
        Assert.Null(catalog.Find("rg35xx-2024")!.PairWith);
        Assert.Null(catalog.Find("rg35xx-sp")!.PairWith);
    }

    [Fact]
    public void Pro_has_one_panel_and_plus_has_a_rev6_tree()
    {
        var catalog = Load();

        var pro = catalog.Find("rg35xx-pro")!;
        Assert.Single(pro.Panels);
        Assert.Equal("sun50i-h700-anbernic-rg35xx-pro.dtb", pro.Panels[0].Dtb);

        var plus = catalog.Find("rg35xx-plus")!;
        Assert.Equal("sun50i-h700-anbernic-rg35xx-plus-rev6-panel.dtb", plus.FindPanel("rev6")!.Dtb);
    }

    private static DeviceCatalog Load()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "devices.json");
        return DeviceCatalog.LoadFile(path);
    }
}
