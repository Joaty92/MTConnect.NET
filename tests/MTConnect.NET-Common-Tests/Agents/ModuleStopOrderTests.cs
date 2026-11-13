// Copyright (c) 2026 TrakHound Inc., All Rights Reserved.
// TrakHound Inc. licenses this file to you under the MIT license.

using System;
using MTConnect.Agents;
using NUnit.Framework;

namespace MTConnect.Tests.Common.Agents
{
    /// <summary>
    /// Pins which modules <see cref="MTConnectAgentModules.Stop"/> treats as outputs. Outputs
    /// (relays, servers, brokers) are stopped after every other module, so what an input
    /// reports as it stops (an SHDR adapter marks its Device UNAVAILABLE) still reaches them.
    /// The classification uses each module type's public <c>ConfigurationTypeId</c> constant,
    /// the same field <see cref="MTConnectAgentModules.Load"/> matches configuration against.
    /// </summary>
    [TestFixture]
    public class ModuleStopOrderTests
    {
        private sealed class ShdrAdapterModule : MTConnectAgentModule
        {
            public const string ConfigurationTypeId = "shdr-adapter";
            public ShdrAdapterModule() : base(null) { }
        }

        private sealed class MqttAdapterModule : MTConnectAgentModule
        {
            public const string ConfigurationTypeId = "mqtt-adapter";
            public MqttAdapterModule() : base(null) { }
        }

        private sealed class MqttRelayModule : MTConnectAgentModule
        {
            public const string ConfigurationTypeId = "mqtt-relay";
            public MqttRelayModule() : base(null) { }
        }

        private sealed class SparkplugRelayModule : MTConnectAgentModule
        {
            public const string ConfigurationTypeId = "sparkplug-relay";
            public SparkplugRelayModule() : base(null) { }
        }

        private sealed class HttpServerModule : MTConnectAgentModule
        {
            public const string ConfigurationTypeId = "http-server";
            public HttpServerModule() : base(null) { }
        }

        private sealed class MqttBrokerModule : MTConnectAgentModule
        {
            public const string ConfigurationTypeId = "mqtt-broker";
            public MqttBrokerModule() : base(null) { }
        }

        private sealed class WebUiModule : MTConnectAgentModule
        {
            public const string ConfigurationTypeId = "web-ui";
            public WebUiModule() : base(null) { }
        }

        private sealed class NoTypeIdModule : MTConnectAgentModule
        {
            public NoTypeIdModule() : base(null) { }
        }

        [TestCase(typeof(MqttRelayModule))]
        [TestCase(typeof(SparkplugRelayModule))]
        [TestCase(typeof(HttpServerModule))]
        [TestCase(typeof(MqttBrokerModule))]
        [TestCase(typeof(WebUiModule))]
        public void Relays_servers_and_brokers_are_outputs(Type moduleType)
        {
            var module = (IMTConnectAgentModule)Activator.CreateInstance(moduleType)!;

            Assert.That(MTConnectAgentModules.IsOutputModule(module), Is.True);
        }

        [TestCase(typeof(ShdrAdapterModule))]
        [TestCase(typeof(MqttAdapterModule))]
        [TestCase(typeof(NoTypeIdModule))]
        public void Adapters_and_unknown_modules_are_inputs(Type moduleType)
        {
            var module = (IMTConnectAgentModule)Activator.CreateInstance(moduleType)!;

            Assert.That(MTConnectAgentModules.IsOutputModule(module), Is.False);
        }

        [Test]
        public void Null_is_not_an_output()
        {
            Assert.That(MTConnectAgentModules.IsOutputModule(null), Is.False);
        }
    }
}
