using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using XPlaneConnector;

namespace nvan.XPlaneConnector
{
    internal class XPlaneHttpApi
    {
        private HttpClient _httpClient = new HttpClient();
        private string _url;

        internal XPlaneHttpApi(IPAddress address, UInt16 port)
        {
            _url = "http://" + address.ToString() + ":" + port.ToString();
        }

        private string GetUrlFromEndpoint(string endpoint)
        {
            return _url + "/api/v2/" + endpoint;
        }

        internal async Task SetDatarefAsync(Dataref dataref, dynamic value)
        {
            try
            {
                await _httpClient.PatchAsJsonAsync(
                    GetUrlFromEndpoint("datarefs/" + dataref.Id + "/value" + (dataref.Index != null ? "?index=" + dataref.Index : "")),
                    new JsonObject
                    {
                        ["data"] = (value is string)
                            ? Convert.ToBase64String(Encoding.UTF8.GetBytes(value))
                            : value
                    }
                );
            }
            catch
            {
                throw new DisconnectedFromServerException();
            }
        }

        // Method only used when getting once, not on subscription
        internal async Task<dynamic> GetDatarefAsync(Dataref dataref)
        {
            JsonObject? response = null;
            try
            {
                response = await _httpClient.GetFromJsonAsync<JsonObject>(
                    GetUrlFromEndpoint("datarefs/" + dataref.Id + "/value" + (dataref.Index != null ? "?index=" + dataref.Index : ""))
                );
            }
            catch { }

            if (response == null)
            {
                throw new DisconnectedFromServerException();
            }

            if (response["error_code"]?.GetValue<string>() == "index_out_of_range")
            {
                throw new DatarefIndexOutOfRangeException();
            }

            if (!response.ContainsKey("data"))
            {
                throw new DatarefNotFoundException();
            }

            dynamic? value = dataref.ConvertJsonNodeToDynamic(response["data"]![0]!);

            if (value == null)
            {
                throw new DatarefConversionException();
            }

            if (value?.GetType() == typeof(string))
            {
                return Encoding.UTF8.GetString(Convert.FromBase64String(value));
            }

            return value;
        }

        internal async Task FindDataref(Dataref dataref)
        {
            JsonObject? response = null;
            try
            {
                response = await _httpClient.GetFromJsonAsync<JsonObject>(
                    GetUrlFromEndpoint("datarefs") + "?filter[name]=" + dataref.GetInternalName() + "&filter[status]=CURRENT"
                );
            }
            catch { }

            if (response == null)
            {
                throw new DisconnectedFromServerException();
            }

            if (!response.ContainsKey("data"))
            {
                throw new DatarefNotFoundException();
            }

            var datarefInfo = response["data"]![0]!;
            dataref.Id = datarefInfo["id"]!.GetValue<UInt64>();
            dataref.writable = datarefInfo["is_writable"]!.GetValue<bool>();
            dataref.type = datarefInfo["value_type"]!.GetValue<string>().Split('_')[0];

            if (dataref.Index != null && !datarefInfo["value_type"]!.GetValue<string>().Contains("_array"))
            {
                throw new DatarefIsNotArrayException();
            }

            if (dataref.Index == null && datarefInfo["value_type"]!.GetValue<string>().Contains("_array"))
            {
                throw new DatarefArrayWithNoIndexException();
            }
        }

        internal async Task FindCommand(Command command)
        {
            JsonObject? response = null;
            try
            {
                response = await _httpClient.GetFromJsonAsync<JsonObject>(
                    GetUrlFromEndpoint("commands") + "?filter[name]=" + command.Name + "&filter[status]=CURRENT"
                );
            }
            catch { }

            if (response == null)
            {
                throw new DisconnectedFromServerException();
            }

            if (!response.ContainsKey("data"))
            {
                throw new CommandNotFoundException();
            }

            var commandInfo = response["data"]![0]!;
            command.Id = commandInfo["id"]!.GetValue<UInt64>();
        }
    }
}
