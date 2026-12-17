// Copyright (c) 2024 TrakHound Inc., All Rights Reserved.
// TrakHound Inc. licenses this file to you under the MIT license.

namespace MTConnect
{
    /// <summary>
    /// Fork addition. What the last level of an observation topic is when the relay uses the
    /// Entity topic structure.
    /// </summary>
    public enum MqttObservationTopicKey
    {
        /// <summary>
        /// The DataItem Id, as upstream does:
        /// <c>{TopicPrefix}/Devices/{DeviceUuid}/Observations/{DataItemId}</c>.
        /// </summary>
        Id,

        /// <summary>
        /// The DataItem's <c>name</c> when it has one that no other DataItem of the same Device
        /// shares; otherwise the DataItem Id. Because Device files usually give the same signal the
        /// same name on every machine, one subscription such as
        /// <c>{TopicPrefix}/Devices/+/Observations/avail</c> then covers the whole fleet.
        /// </summary>
        Name
    }
}
