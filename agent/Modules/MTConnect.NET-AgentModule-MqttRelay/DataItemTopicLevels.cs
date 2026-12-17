// Copyright (c) 2024 TrakHound Inc., All Rights Reserved.
// TrakHound Inc. licenses this file to you under the MIT license.

using MTConnect.Devices;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace MTConnect
{
    /// <summary>
    /// Fork addition. Chooses the last level of each observation topic when the relay runs with
    /// <c>observationTopicKey: Name</c>.
    /// </summary>
    /// <remarks>
    /// A DataItem is published under its <c>name</c> when it has one that can be an MQTT topic
    /// level and no other DataItem of the same Device ends up with the same level. Every other
    /// DataItem is published under its Id, exactly as with <c>observationTopicKey: Id</c>.
    /// The levels are worked out per Device model, again whenever the Agent replaces that model
    /// (a changed Device file), and each DataItem that had to fall back to its Id because of a
    /// clash or an unusable name is reported once per model through <see cref="Warning"/>.
    /// </remarks>
    internal sealed class DataItemTopicLevels
    {
        private static readonly char[] _notAllowedInLevel = { '/', '+', '#', '\0' };

        private sealed class DeviceLevels
        {
            public DeviceLevels(IDevice device, IReadOnlyDictionary<string, string> levels, HashSet<string> reported, ConcurrentDictionary<string, bool> unknown)
            {
                Device = device;
                Levels = levels;
                Reported = reported;
                Unknown = unknown;
            }

            public IDevice Device { get; }

            /// <summary>Last topic level by DataItem Id.</summary>
            public IReadOnlyDictionary<string, string> Levels { get; }

            /// <summary>Warnings already raised for this Device model.</summary>
            public HashSet<string> Reported { get; }

            /// <summary>DataItem Ids that were looked up but missing when the levels were built.</summary>
            public ConcurrentDictionary<string, bool> Unknown { get; }
        }

        private readonly Func<string, IDevice> _getDevice;
        private readonly ConcurrentDictionary<string, DeviceLevels> _devices = new ConcurrentDictionary<string, DeviceLevels>();

        /// <summary>
        /// Raised once per Device model for each problem that made a DataItem fall back to its Id,
        /// with the Device it concerns, so the caller can choose how loudly to report it.
        /// </summary>
        public event Action<IDevice, string> Warning;

        /// <param name="getDevice">Returns the Agent's current model for a Device UUID, or null.</param>
        public DataItemTopicLevels(Func<string, IDevice> getDevice)
        {
            _getDevice = getDevice ?? throw new ArgumentNullException(nameof(getDevice));
        }

        /// <summary>
        /// The last topic level for one DataItem of one Device. Falls back to the DataItem Id when
        /// the Device or the DataItem is not known.
        /// </summary>
        public string GetLevel(string deviceUuid, string dataItemId)
        {
            if (string.IsNullOrEmpty(deviceUuid) || string.IsNullOrEmpty(dataItemId)) return dataItemId;

            var device = _getDevice(deviceUuid);
            if (device == null) return dataItemId;

            // The Agent swaps in a new IDevice object whenever a Device's model changes, so a
            // reference check is enough to notice a reloaded Device file.
            if (!_devices.TryGetValue(deviceUuid, out var entry) || !ReferenceEquals(entry.Device, device))
            {
                entry = Refresh(deviceUuid, device, null);
            }

            if (entry.Levels.TryGetValue(dataItemId, out var level)) return level;

            // Not in the model the levels were built from, so the Device may have gained DataItems
            // without being replaced. Rebuild at most once per unknown Id, so an Id the model never
            // has cannot cause a rebuild for every observation.
            if (entry.Unknown.TryAdd(dataItemId, true))
            {
                entry = Refresh(deviceUuid, device, entry);
                if (entry.Levels.TryGetValue(dataItemId, out level)) return level;
            }

            return dataItemId;
        }

        private DeviceLevels Refresh(string deviceUuid, IDevice device, DeviceLevels previous)
        {
            var levels = Build(device, out var warnings);
            var entry = new DeviceLevels(
                device,
                levels,
                previous?.Reported ?? new HashSet<string>(StringComparer.Ordinal),
                previous?.Unknown ?? new ConcurrentDictionary<string, bool>(StringComparer.Ordinal));
            _devices[deviceUuid] = entry;

            var handler = Warning;
            lock (entry.Reported)
            {
                foreach (var warning in warnings)
                {
                    if (entry.Reported.Add(warning) && handler != null) handler(device, warning);
                }
            }

            return entry;
        }

        /// <summary>
        /// Works out the last topic level for every DataItem of a Device, keyed by DataItem Id.
        /// </summary>
        internal static IReadOnlyDictionary<string, string> Build(IDevice device, out List<string> warnings)
        {
            warnings = new List<string>();
            var levels = new Dictionary<string, string>(StringComparer.Ordinal);

            var dataItems = device?.GetDataItems();
            if (dataItems == null) return levels;

            foreach (var dataItem in dataItems)
            {
                if (dataItem == null || string.IsNullOrEmpty(dataItem.Id) || levels.ContainsKey(dataItem.Id)) continue;

                var name = dataItem.Name;
                if (string.IsNullOrEmpty(name))
                {
                    levels.Add(dataItem.Id, dataItem.Id);
                }
                else if (!IsUsableLevel(name))
                {
                    levels.Add(dataItem.Id, dataItem.Id);
                    warnings.Add($"Device '{device.Uuid}': DataItem '{dataItem.Id}' has the name '{name}', which cannot be an MQTT topic level; publishing it under its Id instead");
                }
                else
                {
                    levels.Add(dataItem.Id, name);
                }
            }

            // Two DataItems must never share a topic: each would overwrite the other's retained
            // value. Every DataItem in a clash goes back to its Id. Putting one back can clash
            // with another DataItem's name, so repeat until nothing clashes. Each pass puts at
            // least one DataItem back on its Id, and Ids are unique, so this ends.
            while (true)
            {
                var clashes = levels
                    .GroupBy(o => o.Value, StringComparer.Ordinal)
                    .Where(g => g.Count() > 1)
                    .OrderBy(g => g.Key, StringComparer.Ordinal)
                    .ToList();

                var changed = false;
                foreach (var clash in clashes)
                {
                    var ids = clash.Select(o => o.Key).OrderBy(o => o, StringComparer.Ordinal).ToList();
                    var named = ids.Where(id => !string.Equals(levels[id], id, StringComparison.Ordinal)).ToList();
                    if (named.Count == 0) continue;

                    warnings.Add($"Device '{device.Uuid}': DataItems {string.Join(", ", ids.Select(id => $"'{id}'"))} would all publish to topic level '{clash.Key}'; publishing them under their Ids instead");
                    foreach (var id in named) levels[id] = id;
                    changed = true;
                }

                if (!changed) break;
            }

            return levels;
        }

        /// <summary>
        /// Whether a name can be one MQTT topic level: not empty, and no level separator,
        /// wildcard or null character.
        /// </summary>
        internal static bool IsUsableLevel(string name) =>
            !string.IsNullOrEmpty(name) && name.IndexOfAny(_notAllowedInLevel) < 0;
    }
}
