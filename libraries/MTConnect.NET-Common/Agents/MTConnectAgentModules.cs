// Copyright (c) 2024 TrakHound Inc., All Rights Reserved.
// TrakHound Inc. licenses this file to you under the MIT license.

using MTConnect.Configurations;
using MTConnect.Logging;
using System;
using System.Collections.Generic;

namespace MTConnect.Agents
{
    /// <summary>
    /// Discovers <see cref="IMTConnectAgentModule"/> implementations from loaded assemblies, instantiates the ones enabled in the Agent configuration, and relays their lifecycle calls and log events.
    /// </summary>
    public class MTConnectAgentModules
    {
        private static readonly List<Type> _moduleTypes = new List<Type>();
        private static readonly Dictionary<string, IMTConnectAgentModule> _modules = new Dictionary<string, IMTConnectAgentModule>();
        private static readonly object _lock = new object();
        private static readonly List<Type> _registeredTypes = new List<Type>();


        /// <summary>
        /// The module types registered with <see cref="Register{T}"/>, in registration order (a snapshot; types found only by the DLL scan are not included).
        /// </summary>
        public static IReadOnlyList<Type> RegisteredTypes
        {
            get { lock (_lock) return _registeredTypes.ToArray(); }
        }


        /// <summary>
        /// Registers an agent module type explicitly. Agent module types are otherwise found by scanning the DLLs in the application directory; registering a type explicitly also works where that scan finds nothing (single-file, trimmed or AOT publishing, or a type defined in the host application's own assembly loaded from elsewhere). A registered type is only instantiated when it is enabled in the configuration, the same as a scanned one, and a type that is both registered and found by the scan is loaded once.
        /// </summary>
        /// <typeparam name="T">The module type to register.</typeparam>
        public static void Register<T>() where T : IMTConnectAgentModule => Register(typeof(T));

        /// <summary>
        /// Registers an agent module type explicitly. See <see cref="Register{T}"/>.
        /// </summary>
        /// <param name="moduleType">The module type to register; it must implement <see cref="IMTConnectAgentModule"/> and be a concrete class.</param>
        public static void Register(Type moduleType)
        {
            if (moduleType == null) throw new ArgumentNullException(nameof(moduleType));
            if (!typeof(IMTConnectAgentModule).IsAssignableFrom(moduleType) || moduleType.IsInterface || moduleType.IsAbstract)
            {
                throw new ArgumentException($"{moduleType.FullName} is not a concrete IMTConnectAgentModule", nameof(moduleType));
            }

            lock (_lock)
            {
                if (!_registeredTypes.Contains(moduleType)) _registeredTypes.Add(moduleType);
            }
        }

        private readonly IAgentApplicationConfiguration _configuration;
        private readonly IMTConnectAgentBroker _mtconnectAgent;


        /// <summary>
        /// Raised once for each module after it has been instantiated and is ready to be started.
        /// </summary>
        public event EventHandler<IMTConnectAgentModule> ModuleLoaded;

        /// <summary>
        /// Raised when any hosted module emits a log entry.
        /// </summary>
        public event MTConnectLogEventHandler LogReceived;


        /// <summary>
        /// Initializes a new instance bound to the given Agent configuration and Agent broker.
        /// </summary>
        /// <param name="configuration">The Agent configuration used to determine which modules are enabled and how many instances to create.</param>
        /// <param name="mtconnectAgent">The Agent broker passed to each module instance.</param>
        public MTConnectAgentModules(IAgentApplicationConfiguration configuration, IMTConnectAgentBroker mtconnectAgent)
        {
            _configuration = configuration;
            _mtconnectAgent = mtconnectAgent;
        }

        /// <summary>
        /// Discover all available module types and create instances for every module that is enabled in the configuration.
        /// </summary>
        public void Load()
        {
            InitializeModules();

            Type[] moduleTypes;
            lock (_lock) moduleTypes = _moduleTypes.ToArray();
            if (!moduleTypes.IsNullOrEmpty())
            {
                foreach (var moduleType in moduleTypes)
                {
                    var configurationTypeId = GetConfigurationTypeId(moduleType);
                    if (configurationTypeId != null)
                    {
                        var moduleConfigurations = _configuration.GetModules(configurationTypeId);
                        if (!moduleConfigurations.IsNullOrEmpty())
                        {
                            foreach (var moduleConfiguration in moduleConfigurations)
                            {
                                try
                                {
                                    // Create new Instance of the Controller and add to cached dictionary
                                    var module = (IMTConnectAgentModule)Activator.CreateInstance(moduleType, new object[] { _mtconnectAgent, moduleConfiguration });
                                    module.LogReceived += HandleModuleLogReceived;

                                    var moduleId = Guid.NewGuid().ToString();

                                    if (ModuleLoaded != null) ModuleLoaded.Invoke(this, module);

                                    lock (_lock) _modules.Add(moduleId, module);
                                }
                                catch { }
                            }
                        }
                        else
                        {
                            if (_configuration.IsModuleConfigured(configurationTypeId))
                            {
                                var moduleCount = _configuration.GetModuleCount(configurationTypeId);
                                if (moduleCount > 0)
                                {
                                    for (int i = 0; i < moduleCount; i++)
                                    {
                                        try
                                        {
                                            // Create new Instance of the Controller and add to cached dictionary
                                            var module = (IMTConnectAgentModule)Activator.CreateInstance(moduleType, new object[] { _mtconnectAgent, null });
                                            module.LogReceived += HandleModuleLogReceived;

                                            var moduleId = Guid.NewGuid().ToString();

                                            if (ModuleLoaded != null) ModuleLoaded.Invoke(this, module);

                                            lock (_lock) _modules.Add(moduleId, module);
                                        }
                                        catch { }
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Invoke <see cref="IMTConnectAgentModule.StartBeforeLoad(bool)"/> on every loaded module.
        /// </summary>
        /// <param name="initializeDataItems">When <c>true</c>, modules should initialize DataItems with their default observations.</param>
        public void StartBeforeLoad(bool initializeDataItems)
        {
            Dictionary<string, IMTConnectAgentModule> modules;
            lock (_lock) modules = _modules;
            if (!modules.IsNullOrEmpty())
            {
                foreach (var module in modules)
                {
                    module.Value.StartBeforeLoad(initializeDataItems);
                }
            }
        }

        /// <summary>
        /// Invoke <see cref="IMTConnectAgentModule.StartAfterLoad(bool)"/> on every loaded module.
        /// </summary>
        /// <param name="initializeDataItems">When <c>true</c>, modules should initialize DataItems with their default observations.</param>
        public void StartAfterLoad(bool initializeDataItems)
        {
            Dictionary<string, IMTConnectAgentModule> modules;
            lock (_lock) modules = _modules;
            if (!modules.IsNullOrEmpty())
            {
                foreach (var module in modules)
                {
                    module.Value.StartAfterLoad(initializeDataItems);
                }
            }
        }

        /// <summary>
        /// Configuration type ids of the modules that pass data OUT of the Agent (relays, servers,
        /// brokers). They are stopped after every other module, so what an input module reports as it
        /// stops (an SHDR adapter marks its Device UNAVAILABLE) still reaches them.
        /// </summary>
        private static readonly HashSet<string> _outputModuleTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "http-server", "mqtt-broker", "mqtt-relay", "sparkplug-relay", "web-ui"
        };

        /// <summary>
        /// Returns <c>true</c> for a module that passes data out of the Agent (relay, server or broker),
        /// judged by its <c>ConfigurationTypeId</c>. Everything else, including a module of unknown type,
        /// counts as an input and is stopped first.
        /// </summary>
        /// <param name="module">The module to classify.</param>
        public static bool IsOutputModule(IMTConnectAgentModule module)
        {
            var configurationTypeId = module != null ? GetConfigurationTypeId(module.GetType()) : null;
            return configurationTypeId != null && _outputModuleTypes.Contains(configurationTypeId);
        }

        /// <summary>
        /// Invoke <see cref="IMTConnectAgentModule.Stop"/> on every loaded input module (adapters and
        /// anything else that is not a relay, server or broker) and remove them from the module cache.
        /// The output modules keep running, so they still pass on what the inputs report as they stop.
        /// </summary>
        public void StopInputs()
        {
            StopWhere(module => !IsOutputModule(module));
        }

        /// <summary>
        /// Invoke <see cref="IMTConnectAgentModule.Stop"/> on every loaded module, input modules first and
        /// output modules (relays, servers, brokers) last, and clear the module cache.
        /// </summary>
        public void Stop()
        {
            StopWhere(module => !IsOutputModule(module));
            StopWhere(module => true);
        }

        private static void StopWhere(Func<IMTConnectAgentModule, bool> predicate)
        {
            var selected = new List<IMTConnectAgentModule>();
            lock (_lock)
            {
                var keys = new List<string>();
                foreach (var module in _modules)
                {
                    if (predicate(module.Value))
                    {
                        keys.Add(module.Key);
                        selected.Add(module.Value);
                    }
                }
                foreach (var key in keys) _modules.Remove(key);
            }

            foreach (var module in selected)
            {
                module.Stop();
            }
        }


        private static void InitializeModules()
        {
            lock (_lock)
            {
                _moduleTypes.Clear();
                _moduleTypes.AddRange(_registeredTypes);
            }

            var assemblies = Assemblies.Get();
            if (!assemblies.IsNullOrEmpty())
            {
                foreach (var assembly in assemblies)
                {
                    try
                    {
                        var assemblyTypes = assembly.GetTypes();
                        if (!assemblyTypes.IsNullOrEmpty())
                        {
                            foreach (var type in assemblyTypes)
                            {
                                if (typeof(IMTConnectAgentModule).IsAssignableFrom(type) && !type.IsInterface && !type.IsAbstract)
                                {
                                    lock (_lock) { if (!_moduleTypes.Contains(type)) _moduleTypes.Add(type); }
                                }
                            }
                        }
                    }
                    catch { }
                }
            }
        }

        private void HandleModuleLogReceived(object sender, MTConnectLogLevel logLevel, string message, string logId = null)
        {
            if (LogReceived != null) LogReceived.Invoke(sender, logLevel, message, logId);
        }

        private static string GetConfigurationTypeId(Type type)
        {
            if (type != null)
            {
                try
                {
                    var configurationTypeIdField = type.GetField("ConfigurationTypeId");

                    return configurationTypeIdField.GetValue(null)?.ToString();
                }
                catch { }
            }

            return null;
        }
    }
}
