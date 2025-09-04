using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json.Nodes;

namespace nvan.XPlaneConnector
{
    internal class XPlaneWSApi
    {
        private ClientWebSocket _ws;
        private Uri _uri;
        private XPlaneConnector _connector;

        internal XPlaneWSApi(IPAddress address, UInt16 port, XPlaneConnector connector)
        {
            _ws = new ClientWebSocket();
            _uri = new Uri("ws://" + address.ToString() + ":" + port.ToString() + "/api/v2");
            _connector = connector;
        }

        internal async Task StartAsync()
        {
            await _ws.ConnectAsync(_uri, CancellationToken.None);
            _ = Task.Run(ListenAsync);
        }

        internal async Task StopAsync()
        {
            await _ws.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
        }

        internal async Task SendMessage(string message)
        {
            await _ws.SendAsync(
                Encoding.UTF8.GetBytes(message),
                WebSocketMessageType.Text,
                true,
                CancellationToken.None
            );
        }

        private async Task ListenAsync()
        {
            byte[] buffer = new byte[1024 * 4];
            MemoryStream ms = new MemoryStream();

            while (_ws.State == WebSocketState.Open)
            {
                WebSocketReceiveResult result;
                do
                {
                    result = await _ws.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
                    ms.Write(buffer, 0, result.Count);
                } while (!result.EndOfMessage);

                ParseMessage(Encoding.UTF8.GetString(ms.ToArray()));
                ms.SetLength(0);
            }
        }

        private void ParseMessage(string message)
        {
            JsonObject jsonMessage = JsonNode.Parse(message)!.AsObject();

            if (!jsonMessage.ContainsKey("type"))
                return;

            if (jsonMessage["type"]!.GetValue<string>() != "dataref_update_values")
                return;

            if (!jsonMessage.ContainsKey("data"))
                return;

            foreach (KeyValuePair<string, JsonNode> data in jsonMessage["data"]!.AsObject()!)
            {
                var datarefId = UInt64.Parse(data.Key);
                if (_connector.SuscribedIndices[datarefId] is Dataref)
                {
                    Dataref dataref = (Dataref)_connector.SuscribedIndices[datarefId];

                    var newValue = dataref.ConvertJsonNodeToDynamic(data.Value);

                    if (dataref._value == newValue)
                        continue;

                    dataref._value = newValue;
                    _ = _connector.RaiseDatarefUpdate(dataref);
                    continue;
                }

                byte i = 0;
                foreach (KeyValuePair<byte, Dataref> suscribedIndex in (SortedList<byte, Dataref>)_connector.SuscribedIndices[datarefId])
                {
                    var newValue = suscribedIndex.Value.ConvertJsonNodeToDynamic(data.Value[i++]!);
                    if (suscribedIndex.Value._value == newValue)
                        continue;

                    suscribedIndex.Value._value = newValue;
                    _ = _connector.RaiseDatarefUpdate(suscribedIndex.Value);
                }
            }
        }

        private async Task SendMessageAsync(JsonObject message)
        {
            await _ws.SendAsync(
                Encoding.UTF8.GetBytes(message.ToJsonString()),
                WebSocketMessageType.Text,
                true,
                CancellationToken.None
            );
        }

        internal async Task SendCommand(Command command, Command.SendType sendType)
        {
            JsonObject commandObject = new JsonObject
            {
                ["id"] = command.Id,
                ["is_active"] = sendType != Command.SendType.End
            };
            if (sendType == Command.SendType.Once)
            {
                commandObject.Add("duration", 0);
            }

            JsonObject message = new JsonObject
            {
                ["req_id"] = 0,
                ["type"] = "command_set_is_active",
                ["params"] = new JsonObject
                {
                    ["commands"] = new JsonArray { commandObject }
                }
            };

            await SendMessageAsync(message);
        }

        private async Task SendDatarefSubscriptionMessageAsync(
            Dataref dataref,
            bool subscribe
        )
        {
            JsonObject datarefObject = new JsonObject
            {
                ["id"] = dataref.Id,
            };

            if (dataref.Index != null)
            {
                datarefObject.Add("index", dataref.Index);
            }

            JsonObject message = new JsonObject
            {
                ["req_id"] = 0,
                ["type"] = subscribe ? "dataref_subscribe_values" : "dataref_unsubscribe_values",
                ["params"] = new JsonObject
                {
                    ["datarefs"] = new JsonArray { datarefObject }
                }
            };

            await SendMessageAsync(message);
        }

        internal async Task SubscribeToDatarefAsync(Dataref dataref)
        {
            await SendDatarefSubscriptionMessageAsync(dataref, true);
        }

        internal async Task UnsubscribeFromDatarefAsync(Dataref dataref)
        {

            await SendDatarefSubscriptionMessageAsync(dataref, false);
        }
    }
}
