// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using System.Text.Json;

namespace RedivivaFlasher.Core.Devices;

/// <summary>
/// The model list. Version 1 is the file shipped with this program.
/// A later Rediviva release can replace devices.json without a code change,
/// as long as the version stays one the loader understands.
/// </summary>
public sealed class DeviceCatalog
{
    public const int SupportedVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip
    };

    public required int Version { get; init; }

    public required IReadOnlyList<DeviceModel> Models { get; init; }

    public static DeviceCatalog Load(Stream utf8Json)
    {
        var dto = JsonSerializer.Deserialize<CatalogFile>(utf8Json, JsonOptions)
            ?? throw new InvalidDataException("devices.json is empty.");

        if (dto.Version != SupportedVersion)
        {
            throw new InvalidDataException(
                $"devices.json is version {dto.Version}. This program reads version {SupportedVersion}.");
        }

        if (dto.Models is null || dto.Models.Count == 0)
        {
            throw new InvalidDataException("devices.json has no models.");
        }

        var models = new List<DeviceModel>(dto.Models.Count);
        foreach (var model in dto.Models)
        {
            models.Add(ToModel(model));
        }

        return new DeviceCatalog
        {
            Version = dto.Version,
            Models = models
        };
    }

    public static DeviceCatalog LoadFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Load(stream);
    }

    public DeviceModel? Find(string id)
    {
        foreach (var model in Models)
        {
            if (string.Equals(model.Id, id, StringComparison.Ordinal))
            {
                return model;
            }
        }

        return null;
    }

    /// <summary>The paired model, or null when this model is not in an indistinguishable pair.</summary>
    public DeviceModel? Partner(DeviceModel model)
    {
        if (string.IsNullOrEmpty(model.PairWith))
        {
            return null;
        }

        return Find(model.PairWith);
    }

    private static DeviceModel ToModel(ModelFile model)
    {
        if (string.IsNullOrWhiteSpace(model.Id) || string.IsNullOrWhiteSpace(model.DisplayName))
        {
            throw new InvalidDataException("A model in devices.json is missing an id or a display name.");
        }

        if (model.Panels is null || model.Panels.Count == 0)
        {
            throw new InvalidDataException($"Model {model.Id} has no panels.");
        }

        var panels = new List<PanelVariant>(model.Panels.Count);
        foreach (var panel in model.Panels)
        {
            if (string.IsNullOrWhiteSpace(panel.Dtb))
            {
                throw new InvalidDataException($"Model {model.Id} has a panel with no device tree.");
            }

            panels.Add(new PanelVariant
            {
                Id = panel.Id ?? "",
                DisplayName = panel.DisplayName ?? "",
                Dtb = panel.Dtb,
                Warning = panel.Warning ?? "",
                Verified = panel.Verified
            });
        }

        return new DeviceModel
        {
            Id = model.Id,
            DisplayName = model.DisplayName,
            PairWith = string.IsNullOrEmpty(model.PairWith) ? null : model.PairWith,
            Warning = model.Warning ?? "",
            Notes = model.Notes ?? "",
            Verified = model.Verified,
            Panels = panels
        };
    }

    /// <summary>The JSON shape. Kept private so the rest of the program sees <see cref="DeviceModel"/> only.</summary>
    private sealed class CatalogFile
    {
        public int Version { get; set; }

        public List<ModelFile>? Models { get; set; }
    }

    private sealed class ModelFile
    {
        public string? Id { get; set; }

        public string? DisplayName { get; set; }

        public string? PairWith { get; set; }

        public string? Warning { get; set; }

        public string? Notes { get; set; }

        public bool Verified { get; set; }

        public List<PanelFile>? Panels { get; set; }
    }

    private sealed class PanelFile
    {
        public string? Id { get; set; }

        public string? DisplayName { get; set; }

        public string? Dtb { get; set; }

        public string? Warning { get; set; }

        public bool Verified { get; set; }
    }
}
