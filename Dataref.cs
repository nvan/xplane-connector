using System.Text.Json;
using System.Text.Json.Nodes;

namespace nvan.XPlaneConnector
{
    public sealed class Dataref
    {
        private Dataref() { } // Avoid parameterless construct

        private UInt64 _id;
        internal UInt64 Id
        {
            get => _id;
            set => _id = value;
        }

        private byte? _index = null;
        internal byte? Index
        {
            get => _index;
        }

        private string _name;
        public string Name
        {
            get => _name + (_index != null ? "[" + _index + "]" : "");
            set => (_name, _index) = ParseName(value);
        }

        internal static (string, byte?) ParseName(string name)
        {
            return (name.Split('[')[0], name.Contains('[') ? byte.Parse(name.Split('[', ']')[1]) : null);
        }

        internal string GetInternalName()
        {
            return _name;
        }


        public event Action<Dataref>? OnUpdate;
        internal async Task RaiseOnUpdate()
        {
            OnUpdate?.Invoke(this);
        }

        internal XPlaneConnector connector;

        internal bool writable;
        internal string type;

        internal dynamic? _value = null;
        public dynamic? Value
        {
            get => _value;
            set => SetAsync(value);
        }

        internal dynamic? ConvertJsonNodeToDynamic(JsonNode node)
        {
            if (node == null || node is not JsonValue value)
            {
                return null;
            }

            var obj = value.GetValue<JsonElement>();
            if (type == "double") return obj.GetDouble();
            if (type == "float")  return (float)obj.GetDouble();
            if (type == "int")    return obj.GetInt64();
            if (type == "data")   return obj.GetString();

            return null;
        }

        internal static async Task<Dataref> FindAsync(string name, XPlaneConnector connector)
        {
            Dataref dataref = new Dataref { Name = name, connector = connector };
            await connector.httpApi.FindDataref(dataref);

            return dataref;
        }

        public async Task SetAsync(dynamic value)
        {
            if (!writable)
            {
                throw new DatarefNotWritableException();
            }

            _value = value;

            await connector.httpApi.SetDatarefAsync(this, value);
        }

        public async Task<dynamic> GetAsync()
        {
            _value = await connector.httpApi.GetDatarefAsync(this);
            _ = connector.RaiseDatarefUpdate(this);
            return _value;
        }

        public async Task SubscribeAsync()
        {
            await connector.wsApi.SubscribeToDatarefAsync(this);
        }


        public async Task UnsubscribeAsync()
        {
            await connector.wsApi.UnsubscribeFromDatarefAsync(this);
        }
    }
}
