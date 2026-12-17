![MTConnect.NET Logo](https://raw.githubusercontent.com/TrakHound/MTConnect.NET/master/img/logo.png) 

# MTConnect MQTT Relay Module
This Agent Module writes data to an **External** MQTT Broker

## Nuget
<table>
    <thead>
        <tr>
            <td style="font-weight: bold;">Package Name</td>
            <td style="font-weight: bold;">Downloads</td>
            <td style="font-weight: bold;">Link</td>
        </tr>
    </thead>
    <tbody>
        <tr>
            <td>MTConnect.NET-AgentModule-MqttRelay</td>
            <td><img src="https://img.shields.io/nuget/dt/MTConnect.NET-AgentModule-MqttRelay?style=for-the-badge&logo=nuget&label=%20&color=%23333"/></td>
            <td><a href="https://www.nuget.org/packages/MTConnect.NET-AgentModule-MqttRelay">https://www.nuget.org/packages/MTConnect.NET-AgentModule-MqttRelay</a></td>
        </tr>
    </tbody>
</table>

## Configuration
```yaml
modules:
  - mqtt-relay:
      server: localhost
      port: 1883
      topicPrefix: enterprise/site/area/line/cell/MTConnect
      topicStructure: Document
```

* `server` - The MQTT broker hostname. Default is `localhost`

* `port` - The MQTT broker port number. Default is `1883`

* `timeout` - The timeout (in milliseconds) to use for connection and read/write. Default is `5000`

* `reconnectInterval` - The interval (in milliseconds) to delay between disconnections. Default is `10000`

* `username` - Sets the Username to use for authentication
 
* `password` - Sets the Password to use for authentication
 
* `clientId` - Sets the Client ID to use for the connection

* `qos` - Sets the Quality Of Service (Qos) to use. 0 = At Most Once, 1 = At least Once, 2 = Exactly Once. Only applies when `topicStructure` is `Entity`. When `topicStructure` is `Document`, messages are published with QoS 1 (At least Once)

* `useTls` - Sets whether to use TLS or not (true or false)

* `topicPrefix` - The prefix to add to the MQTT topics that are published. Default is `MTConnect`
 
* `topicStructure` - (Document or Entity) Sets how MQTT topics and messages are structured. Default is `Document`

* `observationTopicKey` - (Id or Name) *Fork addition.* With `topicStructure: Entity`, what the last level of each observation topic is. `Id` publishes under the DataItem Id, as upstream does. `Name` publishes under the DataItem's `name` when it has one that no other DataItem of the same Device shares, and under the Id otherwise. Ignored for `Document`. Default is `Id`. See [Observation topics by DataItem name](#observation-topics-by-dataitem-name)

* `currentInterval` - Sets the Interval (in milliseconds) to send Current messages at. Default is `5000`

* `sampleInterval` - Sets the Interval (in milliseconds) to send Sample messages at. Default is `500`

* `documentFormat` - The Document Format ID to use to format the payload. Default is `json-cppagent`

* `indentOutput` - Sets whether to indent the output in each payload. Default is `false`

* `durableRelay` - Enables durable relay mode. When set to `true`, the module saves the sequence number of the last observation it sent to disk and, after a network reconnect or agent restart, relays the observations it missed from the Agent's observation buffer. Observations that are no longer in the Agent's buffer cannot be relayed. Default is `false`.

* `tls` - Sets the TLS settings

    * `pfx` - The PFX certificate settings
        * `certificatePath` - The path to the (.pfx) file
        * `certificatePassword` - The certificate password

    * `pem` - The PEM certificate settings
        * `certificatePath` - The path to the (.pem) file
        * `privateKeyPath` - The path to the key containing the private key
        * `privateKeyPassword` - The certificate password
        * `certificateAuthority` - The path to the (.pem) file containing the Certificate Authority

    * `verifyClientCertificate` - Sets whether the MQTT broker's certificate must be trusted ("true" or "false"). When `false` (default), untrusted certificates are accepted

    * `omitCAValidation` - When `true`, the Certificate Authority is not included in the certificates sent to the MQTT broker ("true" or "false"). Default is `false`

### AWS IoT Configuration Example
```yaml
modules:
  - mqtt-relay:
      server: akljadkfjdlsf-ats.iot.us-east-1.amazonaws.com
      port: 8883
      tls:
        pem:
          certificateAuthority: certs/AmazonRootCA1.pem
          certificatePath: certs/asfdslkafjdslkfjdklsdjf-certificate.pem.crt
          privateKeyPath: certs/sdlkajlksdajfldskjfdldlskfjdslkaj-private.pem.key
      documentFormat: json-cppagent
      currentInterval: 5000
      sampleInterval: 500
      topicPrefix: enterprise/site/area/line/cell/MTConnect
```

### AWS Greengrass Moquette Configuration Example
```yaml
modules:
  - mqtt-relay:
      server: localhost
      port: 8883
      clientId: mtconnect-test # Set the ClientId to the AWS Thing ID
      tls:
        verifyClientCertificate: false
        pem:
          certificateAuthority: certs/AmazonRootCA1.pem
          certificatePath: certs/2316549874654321654984984158961634984794-certificate.pem.crt
          privateKeyPath: certs/2316549874654321654984984158961634984794-private.pem.key
      documentFormat: json-cppagent
      currentInterval: 5000
      sampleInterval: 500
      topicPrefix: enterprise/site/area/line/cell/MTConnect
```

### HiveMQ Configuration Example
```yaml
modules:
  - mqtt-relay:
      server: 5679887d308d402888f32.s1.eu.hivemq.cloud
      port: 8883
      username: mtconnect
      password: mtconnect
      useTls: true
      documentFormat: json-cppagent
      currentInterval: 5000
      sampleInterval: 500
      topicPrefix: enterprise/site/area/line/cell/MTConnect
```

## Topics
When `topicStructure` is `Document`, the following topics are published. Probe, Asset and Agent Available messages are retained; Current and Sample messages are not.

```
[TOPIC_PREFIX]/Probe/[DEVICE_UUID]
[TOPIC_PREFIX]/Current/[DEVICE_UUID]
[TOPIC_PREFIX]/Sample/[DEVICE_UUID]
[TOPIC_PREFIX]/Asset/[DEVICE_UUID]/[ASSET_ID]
[TOPIC_PREFIX]/Agent/[AGENT_UUID]/Available
```

### Observation topics by DataItem name

*Fork addition.* With `topicStructure: Entity`, each observation is published to
`[TOPIC_PREFIX]/Devices/[DEVICE_UUID]/Observations/[DATAITEM_ID]`. DataItem Ids must be unique
across the whole Agent, so Device files usually build the machine into them (`Machine-01_avail`,
`Machine-02_avail`), and one wildcard subscription cannot pick out the same signal on every
machine. With `observationTopicKey: Name` the last level is the DataItem's `name` instead, which
only has to identify the signal within its Device:

```
Device file:  <Device uuid="Machine-01"> ... <DataItem id="Machine-01_avail" name="avail" .../>
Id   (default):  [TOPIC_PREFIX]/Devices/Machine-01/Observations/Machine-01_avail
Name:            [TOPIC_PREFIX]/Devices/Machine-01/Observations/avail
Subscription for every machine:  [TOPIC_PREFIX]/Devices/+/Observations/avail
```

- **The payload does not change.** It still carries `dataItemId`, so a consumer that needs the
  Id reads it from the payload rather than from the topic. The exception is a Condition that
  returns to normal: it is published as an empty array (`[]`), which carries no `dataItemId`, so
  a consumer that records those has only the topic level. With `Name` that level is the name, and
  the consumer has to map it back to the Id, for example from the Device model published on the
  Device topic, or the cleared Condition is stored under a different key from its fault.
- **A DataItem keeps its Id as the topic level** when it has no `name`, when its name contains
  `/`, `+`, `#` or a null character, or when its name would give it the same topic as another
  DataItem of the same Device: a repeated name, or a name equal to another DataItem's Id. In
  the last case every DataItem involved keeps its Id, so none depends on load order, and the
  module logs one warning per clash naming the Device and the DataItems. The levels are worked
  out again, and any clash reported again, when the Agent loads a changed Device file. Clashes
  on the Agent's own Device are logged at Debug instead: it repeats names such as `adapterUri`
  once per adapter by design, and it is not a Device file anyone can edit.
- **Switching an existing relay to `Name` moves its topics.** The broker keeps the retained
  messages on the old Id topics until they are cleared, and subscribers that take the DataItem
  Id from the topic must read it from the payload instead, or for a cleared Condition map the
  name back to the Id, before the switch.
- At start-up the module logs `observation topics use DataItem names` when the setting is in
  effect; an unrecognised key is ignored silently, so that line confirms it.

## Migration: Availability Topic Moved Out of `Probe/#`

In earlier releases the MqttRelay agent module published the agent's
Availability state (Last Will and Testament plus the on-connect retained
"AVAILABLE" message) on a four-segment topic that fell under the
`{TopicPrefix}/Probe/#` wildcard:

```
{TopicPrefix}/Probe/{AgentUuid}/Available   (raw "AVAILABLE" / "UNAVAILABLE" UTF-8 bytes)
```

That broke the contract that every payload under the Probe wildcard is a
JSON document envelope. Subscribers binding to `{TopicPrefix}/Probe/#`
expecting only Probe document JSON would receive a non-JSON Availability
payload and either crash or silently drop the message.

Starting with this release the module emits agent Availability on a
dedicated, non-overlapping topic:

```
{TopicPrefix}/Agent/{AgentUuid}/Availability   (raw "AVAILABLE" / "UNAVAILABLE" UTF-8 bytes)
```

This matches the cppagent reference implementation
([mtconnect/cppagent](https://github.com/mtconnect/cppagent)) which also
publishes JSON document envelopes only under the Probe wildcard and emits
agent status on a dedicated agent / status topic. The Probe wildcard is
now pure-JSON for any subscriber.

### Action required when upgrading

* Subscribers that relied on the old `{TopicPrefix}/Probe/{AgentUuid}/Available`
  topic to track agent Availability must subscribe to
  `{TopicPrefix}/Agent/{AgentUuid}/Availability` instead.
* Fork 1.4.3 renamed the last segment from `Available` to `Availability`, so the topic reads
  like MTConnect's AVAILABILITY item whose values it carries. Subscribers to
  `{TopicPrefix}/Agent/{AgentUuid}/Available` must move to `.../Availability`.
* Any retained-message cleanup tooling pointed at the old topic should be
  updated to clear the new topic on broker rotations.

## Contribution / Feedback
- Please use the [Issues](https://github.com/TrakHound/MTConnect.NET/issues) tab to create issues for specific problems that you may encounter 
- Please feel free to use the [Pull Requests](https://github.com/TrakHound/MTConnect.NET/pulls) tab for any suggested improvements to the source code
- For any other questions or feedback, please contact TrakHound directly at **info@trakhound.com**.

## License
This application and its source code is licensed under the [MIT License](https://choosealicense.com/licenses/mit/) and is free to use.
