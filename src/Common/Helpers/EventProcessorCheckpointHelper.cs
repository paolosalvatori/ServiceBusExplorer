#region Copyright
//=======================================================================================
// Microsoft Azure Customer Advisory Team
//
// This sample is supplemental to the technical guidance published on my personal
// blog at http://blogs.msdn.com/b/paolos/.
//
// Author: Paolo Salvatori
//=======================================================================================
// Copyright (c) Microsoft Corporation. All rights reserved.
//
// LICENSED UNDER THE APACHE LICENSE, VERSION 2.0 (THE "LICENSE"); YOU MAY NOT USE THESE
// FILES EXCEPT IN COMPLIANCE WITH THE LICENSE. YOU MAY OBTAIN A COPY OF THE LICENSE AT
// http://www.apache.org/licenses/LICENSE-2.0
// UNLESS REQUIRED BY APPLICABLE LAW OR AGREED TO IN WRITING, SOFTWARE DISTRIBUTED UNDER THE
// LICENSE IS DISTRIBUTED ON AN "AS IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF ANY
// KIND, EITHER EXPRESS OR IMPLIED. SEE THE LICENSE FOR THE SPECIFIC LANGUAGE GOVERNING
// PERMISSIONS AND LIMITATIONS UNDER THE LICENSE.
//=======================================================================================
#endregion

#region Using Directives

using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ServiceBusExplorer.Utilities.Helpers;
#if NETFRAMEWORK
using Microsoft.ServiceBus.Messaging;
#else
using Lease = ServiceBusExplorer.Helpers.PartitionCheckpoint;
#endif
using Newtonsoft.Json;

#endregion

namespace ServiceBusExplorer.Helpers
{
    public class EventProcessorCheckpointHelper
    {
        #region Private Constants
        //***************************
        // Constants
        //***************************
        private const string FileName = "EventHubPartitionCheckpoints.json";
        // Hyphens are valid in each identity component. Length prefixes keep tuples distinct.
        private static string Key(string ns, string hub, string group) =>
            string.Concat(ns?.Length ?? -1, ":", ns, hub?.Length ?? -1, ":", hub, group);

        #endregion

        #region Private Static Fields
        private static readonly Dictionary<string, EventProcessorCheckpointInfo> mapDictionary = new Dictionary<string, EventProcessorCheckpointInfo>();
        private static readonly string filePath = Path.Combine(DesktopPackage.IsPackaged
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Service Bus Explorer")
            : Environment.CurrentDirectory, FileName);
        private static List<EventProcessorCheckpointInfo> itemList;
        private static bool canWriteCheckpoints;
        private static bool pendingSanitizedWrite;
        private static byte[] lastReadHash;
        #endregion

        #region Public Static Methods
        /// <summary>
        /// Reads the checkpoints for event hub partitions from a JSON file in the current directory.
        /// </summary>
        public static void ReadCheckpoints()
        {
            lock (mapDictionary)
            {
                lock (filePath)
                {
                    // A failed read must never authorize overwriting the existing file.
                    canWriteCheckpoints = false;
                    pendingSanitizedWrite = false;
                    var loaded = new List<EventProcessorCheckpointInfo>();
                    var fileBytes = File.Exists(filePath) ? File.ReadAllBytes(filePath) : null;
                    if (fileBytes != null)
                    {
                        using (var stream = new MemoryStream(fileBytes, writable: false))
                            loaded = JsonSerializerHelper.Deserialize<List<EventProcessorCheckpointInfo>>(stream)
                                ?? new List<EventProcessorCheckpointInfo>();
                    }
                    lastReadHash = Hash(fileBytes);
                    var changed = false;
                    foreach (var item in loaded)
                    {
                        if (item == null) { changed = true; continue; }
                        var normalized = EventHubCheckpointIdentity.NormalizeStoredNamespace(item.Namespace);
                        changed |= normalized != item.Namespace || normalized == null;
                        item.Namespace = normalized;
                    }
                    var normalizedItems = loaded.Where(item => item?.Namespace != null)
                        .GroupBy(item => Key(item.Namespace, item.EventHub, item.ConsumerGroup))
                        .Select(group => new EventProcessorCheckpointInfo
                        {
                            Namespace = group.First().Namespace,
                            EventHub = group.First().EventHub,
                            ConsumerGroup = group.First().ConsumerGroup,
                            Leases = group.SelectMany(item => item.Leases ?? new Dictionary<string, Lease>())
                                .Where(pair => pair.Value != null)
                                .GroupBy(pair => pair.Key)
                                .ToDictionary(partition => partition.Key, partition => partition
                                    .OrderByDescending(pair => pair.Value.SequenceNumber)
                                    // Equal sequences choose a stable full-lease representation, not file order.
                                    .ThenBy(pair => JsonConvert.SerializeObject(pair.Value), StringComparer.Ordinal)
                                    .First().Value)
                        }).ToList();
                    mapDictionary.Clear();
                    itemList = normalizedItems;
                    foreach (var item in itemList)
                        mapDictionary.Add(Key(item.Namespace, item.EventHub, item.ConsumerGroup), item);
                    pendingSanitizedWrite = changed;
                    canWriteCheckpoints = true;
                }
            }
        }

        /// <summary>
        /// Writes the checkpoints for event hub partitions to a JSON file in the current directory.
        /// </summary>
        public static void WriteCheckpoints()
        {
            lock (mapDictionary)
            {
                if (!canWriteCheckpoints || itemList == null || (itemList.Count == 0 && !pendingSanitizedWrite && lastReadHash == null))
                {
                    return;
                }

                WriteFile(filePath, JsonSerializerHelper.Serialize(itemList, Formatting.Indented));
                pendingSanitizedWrite = false;
            }
        }

        /// <summary>
        /// Gets the Leases, if any persisted to file, for an event hub partitions in the current namespace.
        /// </summary>
        /// <param name="ns">Namespace name.</param>
        /// <param name="eventHub">Event hub name.</param>
        /// <param name="consumerGroup"></param>
        /// <returns>The in-memory or persisted lease for the event hub partition.</returns>
        public static Dictionary<string, Lease> GetLease(string ns, string eventHub, string consumerGroup)
        {
            lock (mapDictionary)
            {
                if (string.IsNullOrWhiteSpace(ns) ||
                    string.IsNullOrWhiteSpace(eventHub) ||
                    string.IsNullOrWhiteSpace(consumerGroup))
                {
                    return null;
                }
                var key = Key(ns, eventHub, consumerGroup);
                return mapDictionary.ContainsKey(key) ?
                       mapDictionary[key].Leases :
                       null;
            }
        }

        /// <summary>
        /// Gets the Lease, if any persisted to file, for an event hub partition in the current namespace.
        /// </summary>
        /// <param name="ns">Namespace name.</param>
        /// <param name="eventHub">Event hub name.</param>
        /// <param name="consumerGroup">Consumer group</param>
        /// <param name="partitionId">Partition Id.</param>
        /// <returns>The in-memory or persisted lease for the event hub partition.</returns>
        public static Lease GetLease(string ns, string eventHub, string consumerGroup, string partitionId)
        {
            lock (mapDictionary)
            {
                if (string.IsNullOrWhiteSpace(ns) ||
                    string.IsNullOrWhiteSpace(eventHub) ||
                    string.IsNullOrWhiteSpace(consumerGroup) ||
                    string.IsNullOrWhiteSpace(partitionId))
                {
                    return null;
                }
                var key = Key(ns, eventHub, consumerGroup);
                var value = mapDictionary.ContainsKey(key) &&
                       mapDictionary[key].Leases != null &&
                       mapDictionary[key].Leases.ContainsKey(partitionId) ?
                       mapDictionary[key].Leases[partitionId] :
                       GetDefaultLease(partitionId);
                return value;
            }
        }

        /// <summary>
        /// Sets the Lease for an event hub partition in the current namespace. If the lease is null,
        /// the function removes the lease from the internal structure.
        /// </summary>
        /// <param name="ns">Namespace name.</param>
        /// <param name="eventHub">Event hub name.</param>
        /// <param name="consumerGroup">Consumer group</param>
        /// <param name="leases">A dictionary of partition leases.</param>
        public static void SetLease(string ns, string eventHub, string consumerGroup, Dictionary<string, Lease> leases)
        {
            lock (mapDictionary)
            {
                if (string.IsNullOrWhiteSpace(ns) ||
                    string.IsNullOrWhiteSpace(eventHub) ||
                    string.IsNullOrWhiteSpace(consumerGroup))
                {
                    return;
                }
                var key = Key(ns, eventHub, consumerGroup);
                if (mapDictionary.ContainsKey(key))
                {
                    if (leases != null)
                    {
                        mapDictionary[key].Leases = leases;
                    }
                    else
                    {
                        lock (mapDictionary)
                        {
                            itemList.RemoveAll(item => ReferenceEquals(item, mapDictionary[key]));
                            mapDictionary.Remove(key);
                        }
                    }
                }
                else
                {
                    if (leases == null)
                    {
                        return;
                    }

                    var item = new EventProcessorCheckpointInfo
                    {
                        Namespace = ns,
                        EventHub = eventHub,
                        ConsumerGroup =  consumerGroup,
                        Leases = leases
                    };
                    lock (mapDictionary)
                    {
                        // In-memory checkpointing also works when file persistence is disabled.
                        // This does not authorize writing a file that was never successfully read.
                        if (itemList == null) itemList = new List<EventProcessorCheckpointInfo>();
                        itemList.Add(item);
                        mapDictionary.Add(key, item);
                    }
                }
            }
        }

        /// <summary>
        /// Sets the Lease for an event hub partition in the current namespace. If the lease is null,
        /// the function removes the lease from the internal structure.
        /// </summary>
        /// <param name="ns">Namespace name.</param>
        /// <param name="eventHub">Event hub name.</param>
        /// <param name="consumerGroup"></param>
        /// <param name="partitionId">Partition Id.</param>
        /// <param name="lease">The lease for the event hub partition.</param>
        public static void SetLease(string ns, string eventHub, string consumerGroup, string partitionId, Lease lease)
        {
            lock (mapDictionary)
            {
                if (string.IsNullOrWhiteSpace(ns) ||
                    string.IsNullOrWhiteSpace(eventHub) ||
                    string.IsNullOrWhiteSpace(consumerGroup) ||
                    string.IsNullOrWhiteSpace(partitionId))
                {
                    return;
                }
                var key = Key(ns, eventHub, consumerGroup);
                if (mapDictionary.ContainsKey(key))
                {
                    if (lease != null)
                    {
                        if (mapDictionary[key].Leases == null)
                        {
                            mapDictionary[key].Leases = new Dictionary<string, Lease>();
                        }
                        mapDictionary[key].Leases[partitionId] = lease;
                    }
                    else
                    {
                        if (mapDictionary[key].Leases == null ||
                            !mapDictionary[key].Leases.ContainsKey(partitionId))
                        {
                            return;
                        }
                        mapDictionary[key].Leases.Remove(partitionId);
                    }
                }
                else
                {
                    if (lease == null)
                    {
                        return;
                    }
                    var item = new EventProcessorCheckpointInfo
                    {
                        Namespace = ns,
                        EventHub = eventHub,
                        ConsumerGroup = consumerGroup,
                        Leases = new Dictionary<string, Lease> { { partitionId, lease } }
                    };
                    lock (mapDictionary)
                    {
                        // In-memory checkpointing also works when file persistence is disabled.
                        // This does not authorize writing a file that was never successfully read.
                        if (itemList == null) itemList = new List<EventProcessorCheckpointInfo>();
                        itemList.Add(item);
                        if (mapDictionary.ContainsKey(key))
                        {
                            mapDictionary[key].Leases[partitionId] = lease;
                        }
                        else
                        {
                            mapDictionary.Add(key, item);
                        }
                    }
                }
                if (lease != null)
                {
                    mapDictionary[key].Leases[partitionId] = lease;
                }
                else
                {
                    mapDictionary[key].Leases.Remove(partitionId);
                }
            }
        }

        public static Task CheckpointAsync(string ns, string eventHub, string consumerGroup, Lease lease, string offset)
        {
            lock (mapDictionary)
            {
                if (string.IsNullOrWhiteSpace(ns) ||
                    string.IsNullOrWhiteSpace(eventHub) ||
                    string.IsNullOrWhiteSpace(consumerGroup) ||
                    lease == null ||
                    string.IsNullOrWhiteSpace(offset))
                {
                    return Task.CompletedTask;
                }

                lease.Offset = offset;
                SetLease(ns, eventHub, consumerGroup, lease.PartitionId, lease);

                return Task.CompletedTask;
            }
        }
        #endregion

        #region Private Static Methods
        private static void WriteFile(string path, string content)
        {
            if (DesktopPackage.IsPackaged)
                Directory.CreateDirectory(Path.GetDirectoryName(path));
            var bytes = new UTF8Encoding(false).GetBytes(content);
            var pathHash = Hash(Encoding.UTF8.GetBytes(Path.GetFullPath(path).ToUpperInvariant()));
            var mutexName = "ServiceBusExplorer.Checkpoints." + BitConverter.ToString(pathHash).Replace("-", "");
            using (var mutex = new Mutex(false, mutexName))
            {
                try { mutex.WaitOne(); }
                catch (AbandonedMutexException) { /* The previous writer exited. Recheck the file below. */ }
                try
                {
                    var existing = File.Exists(path) ? File.ReadAllBytes(path) : null;
                    var currentHash = Hash(existing);
                    if ((currentHash == null) != (lastReadHash == null) ||
                        (currentHash != null && !currentHash.SequenceEqual(lastReadHash)))
                        throw new IOException("The checkpoint file changed since it was opened. Reload it before saving.");
                    if (existing != null && existing.SequenceEqual(bytes)) return;
                    var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    try
                    {
                        File.WriteAllBytes(temp, bytes);
                        if (existing != null) File.Replace(temp, path, null);
                        else File.Move(temp, path);
                        lastReadHash = Hash(bytes);
                    }
                    finally
                    {
                        if (File.Exists(temp)) File.Delete(temp);
                    }
                }
                finally { mutex.ReleaseMutex(); }
            }
        }

        private static byte[] Hash(byte[] bytes)
        {
            if (bytes == null) return null;
            using (var sha = SHA256.Create()) return sha.ComputeHash(bytes);
        }
        #endregion

        #region Private Static Methods
        private static Lease GetDefaultLease(string partitionId)
        {
            return new Lease
            {
                PartitionId = partitionId,
                SequenceNumber = 0,
                Offset = null,
                Owner = "ServiceBusExplorer",
                Token = null
            };
        }
        #endregion
    }
}
