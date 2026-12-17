// Copyright (c) 2024 TrakHound Inc., All Rights Reserved.
// TrakHound Inc. licenses this file to you under the MIT license.

using System.Collections.Generic;
using MTConnect.Devices;
using NUnit.Framework;

namespace MTConnect.Tests.AgentModule.MqttRelay
{
    /// <summary>
    /// Pins how <c>observationTopicKey: Name</c> picks the last observation topic level for each
    /// DataItem: its name when that is usable and unique within the Device, otherwise its Id, with
    /// one warning per problem per Device model.
    /// </summary>
    [TestFixture]
    public class DataItemTopicLevelsTests
    {
        private static DataItem Item(string id, string name = null) =>
            new DataItem { Id = id, Name = name, Category = DataItemCategory.EVENT, Type = "AVAILABILITY" };

        private static Device Machine(string uuid, params DataItem[] items)
        {
            var device = new Device { Id = uuid, Name = uuid, Uuid = uuid };
            foreach (var item in items) device.AddDataItem(item);
            return device;
        }

        private static (DataItemTopicLevels Levels, List<string> Warnings) Over(params Device[] devices)
        {
            var byUuid = new Dictionary<string, IDevice>();
            foreach (var device in devices) byUuid[device.Uuid] = device;
            return Over(byUuid);
        }

        private static (DataItemTopicLevels Levels, List<string> Warnings) Over(Dictionary<string, IDevice> byUuid)
        {
            var levels = new DataItemTopicLevels(uuid => byUuid.TryGetValue(uuid, out var device) ? device : null);
            var warnings = new List<string>();
            levels.Warning += (device, message) => warnings.Add(message);
            return (levels, warnings);
        }

        [Test]
        public void Uses_the_name_when_it_is_unique()
        {
            var (levels, warnings) = Over(Machine("Machine-01", Item("m01_avail", "avail")));

            Assert.That(levels.GetLevel("Machine-01", "m01_avail"), Is.EqualTo("avail"));
            Assert.That(warnings, Is.Empty);
        }

        [Test]
        public void Uses_the_id_when_there_is_no_name()
        {
            var (levels, warnings) = Over(Machine("Machine-01", Item("Machine-01_p1_X_load")));

            Assert.That(levels.GetLevel("Machine-01", "Machine-01_p1_X_load"), Is.EqualTo("Machine-01_p1_X_load"));
            Assert.That(warnings, Is.Empty);
        }

        [Test]
        public void Same_name_on_two_devices_is_not_a_clash()
        {
            var (levels, warnings) = Over(
                Machine("Machine-01", Item("m01_avail", "avail")),
                Machine("Machine-02", Item("m02_avail", "avail")));

            Assert.That(levels.GetLevel("Machine-01", "m01_avail"), Is.EqualTo("avail"));
            Assert.That(levels.GetLevel("Machine-02", "m02_avail"), Is.EqualTo("avail"));
            Assert.That(warnings, Is.Empty);
        }

        [Test]
        public void Same_name_twice_on_one_device_falls_back_to_both_ids_with_one_warning()
        {
            var (levels, warnings) = Over(Machine("Agent1",
                Item("adapter_a_adapterUri", "adapterUri"),
                Item("adapter_b_adapterUri", "adapterUri"),
                Item("agent_avail", "agent_avail")));

            Assert.That(levels.GetLevel("Agent1", "adapter_a_adapterUri"), Is.EqualTo("adapter_a_adapterUri"));
            Assert.That(levels.GetLevel("Agent1", "adapter_b_adapterUri"), Is.EqualTo("adapter_b_adapterUri"));
            Assert.That(levels.GetLevel("Agent1", "agent_avail"), Is.EqualTo("agent_avail"));
            Assert.That(warnings, Has.Count.EqualTo(1));
            Assert.That(warnings[0], Does.Contain("'adapter_a_adapterUri'").And.Contain("'adapter_b_adapterUri'").And.Contain("'adapterUri'"));
        }

        [Test]
        public void A_name_equal_to_another_items_id_falls_back()
        {
            var (levels, warnings) = Over(Machine("Machine-01",
                Item("m01_load", "load"),
                Item("load")));

            Assert.That(levels.GetLevel("Machine-01", "m01_load"), Is.EqualTo("m01_load"));
            Assert.That(levels.GetLevel("Machine-01", "load"), Is.EqualTo("load"));
            Assert.That(warnings, Has.Count.EqualTo(1));
        }

        [Test]
        public void A_clash_across_components_of_one_device_is_caught()
        {
            var device = Machine("Machine-01", Item("m01_mode", "mode"));
            var path = new Component { Id = "m01_path1", Name = "path1" };
            path.AddDataItem(Item("m01_p1_mode", "mode"));
            device.AddComponent(path);

            var (levels, warnings) = Over(device);

            Assert.That(levels.GetLevel("Machine-01", "m01_mode"), Is.EqualTo("m01_mode"));
            Assert.That(levels.GetLevel("Machine-01", "m01_p1_mode"), Is.EqualTo("m01_p1_mode"));
            Assert.That(warnings, Has.Count.EqualTo(1));
        }

        [TestCase("a/b")]
        [TestCase("a+b")]
        [TestCase("a#")]
        public void A_name_that_cannot_be_a_topic_level_falls_back_with_a_warning(string name)
        {
            var (levels, warnings) = Over(Machine("Machine-01", Item("m01_x", name)));

            Assert.That(levels.GetLevel("Machine-01", "m01_x"), Is.EqualTo("m01_x"));
            Assert.That(warnings, Has.Count.EqualTo(1));
        }

        [Test]
        public void Warnings_are_raised_once_per_model_not_per_observation()
        {
            var (levels, warnings) = Over(Machine("Agent1",
                Item("adapter_a_adapterUri", "adapterUri"),
                Item("adapter_b_adapterUri", "adapterUri")));

            for (var i = 0; i < 100; i++) levels.GetLevel("Agent1", "adapter_a_adapterUri");

            Assert.That(warnings, Has.Count.EqualTo(1));
        }

        [Test]
        public void A_replaced_device_model_is_rebuilt_and_its_clashes_reported_again()
        {
            var byUuid = new Dictionary<string, IDevice>
            {
                ["Machine-01"] = Machine("Machine-01", Item("m01_a", "dup"), Item("m01_b", "dup"))
            };
            var (levels, warnings) = Over(byUuid);
            Assert.That(levels.GetLevel("Machine-01", "m01_a"), Is.EqualTo("m01_a"));

            // The Agent loads a corrected Device file: a new IDevice object with unique names.
            byUuid["Machine-01"] = Machine("Machine-01", Item("m01_a", "a"), Item("m01_b", "b"));
            Assert.That(levels.GetLevel("Machine-01", "m01_a"), Is.EqualTo("a"));
            Assert.That(levels.GetLevel("Machine-01", "m01_b"), Is.EqualTo("b"));

            // And back again: the clash is reported for the new model too.
            byUuid["Machine-01"] = Machine("Machine-01", Item("m01_a", "dup"), Item("m01_b", "dup"));
            Assert.That(levels.GetLevel("Machine-01", "m01_a"), Is.EqualTo("m01_a"));
            Assert.That(warnings, Has.Count.EqualTo(2));
        }

        [Test]
        public void A_data_item_added_to_the_same_model_object_is_picked_up()
        {
            var device = Machine("Machine-01", Item("m01_avail", "avail"));
            var (levels, _) = Over(device);
            Assert.That(levels.GetLevel("Machine-01", "m01_avail"), Is.EqualTo("avail"));

            device.AddDataItem(Item("m01_estop", "estop"));

            Assert.That(levels.GetLevel("Machine-01", "m01_estop"), Is.EqualTo("estop"));
        }

        [Test]
        public void A_warning_names_the_device_it_concerns()
        {
            var agent = new Agent { Id = "agent_1", Name = "Agent", Uuid = "agent-uuid" };
            agent.AddDataItem(Item("adapter_a_adapterUri", "adapterUri"));
            agent.AddDataItem(Item("adapter_b_adapterUri", "adapterUri"));
            var levels = new DataItemTopicLevels(uuid => uuid == agent.Uuid ? agent : null);
            var reported = new List<IDevice>();
            levels.Warning += (device, message) => reported.Add(device);

            levels.GetLevel(agent.Uuid, "adapter_a_adapterUri");

            Assert.That(reported, Has.Count.EqualTo(1));
            Assert.That(reported[0], Is.SameAs(agent));
            Assert.That(reported[0].Type, Is.EqualTo(Agent.TypeId));
        }

        [Test]
        public void An_unknown_device_or_data_item_keeps_its_id()
        {
            var (levels, warnings) = Over(Machine("Machine-01", Item("m01_avail", "avail")));

            Assert.That(levels.GetLevel("Machine-99", "m99_avail"), Is.EqualTo("m99_avail"));
            Assert.That(levels.GetLevel("Machine-01", "not_in_model"), Is.EqualTo("not_in_model"));
            Assert.That(levels.GetLevel(null, "m01_avail"), Is.EqualTo("m01_avail"));
            Assert.That(warnings, Is.Empty);
        }
    }
}
