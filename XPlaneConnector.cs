using System.Net;

namespace nvan.XPlaneConnector
{
    public class XPlaneConnector
    {
        private IPAddress _address;
        private UInt16 _port;

        internal XPlaneHttpApi httpApi;
        internal XPlaneWSApi wsApi;

        private Dictionary<string, Command> _foundCommands = new Dictionary<string, Command>();

        private Dictionary<string, object> _foundDatarefs = new Dictionary<string, object>();

        private List<Dataref> _subscribedDatarefs = new List<Dataref>();

        private Dictionary<UInt64, object> _subscribedIndices = new Dictionary<UInt64, object>();
        internal Dictionary<UInt64, object> SuscribedIndices
        {
            get => _subscribedIndices;
        }

        public XPlaneConnector(
            IPAddress? address = null,
            UInt16 port = 8086
        )
        {
            _address = address ?? IPAddress.Parse("127.0.0.1");
            _port = port;

            httpApi = new XPlaneHttpApi(_address, _port);
            wsApi = new XPlaneWSApi(_address, _port, this);
        }

        public void Start()
        {
            _subscribedIndices.Clear();
            _subscribedDatarefs.Clear();
            _foundDatarefs.Clear();
            _foundCommands.Clear();

            _ = wsApi.StartAsync();
        }

        public event Action<Dataref>? OnDatarefUpdate;
        internal async Task RaiseDatarefUpdate(Dataref dataref)
        {
            OnDatarefUpdate?.Invoke(dataref);
            await dataref.RaiseOnUpdate();
        }

        public async Task<Dataref> FindDatarefAsync(string name)
        {
            (string datarefName, byte? datarefIndex) = Dataref.ParseName(name);
            if (!_foundDatarefs.ContainsKey(datarefName))
            {
                Dataref newDataref = await Dataref.FindAsync(name, this);
                _foundDatarefs[datarefName] = datarefIndex == null
                    ? newDataref
                    : new Dictionary<byte, Dataref>() { { (byte)datarefIndex, newDataref } };

                return newDataref;
            }

            if (datarefIndex == null)
            {
                return (Dataref)_foundDatarefs[datarefName];
            }

            if (((Dictionary<byte, Dataref>)_foundDatarefs[datarefName]).ContainsKey((byte)datarefIndex))
            {
                return ((Dictionary<byte, Dataref>)_foundDatarefs[datarefName])[(byte)datarefIndex];
            }

            Dataref dataref = await Dataref.FindAsync(name, this);
            ((Dictionary<byte, Dataref>)_foundDatarefs[datarefName]).Add((byte)datarefIndex, dataref);
            return dataref;
        }

        public async Task SetDatarefValueAsync(string name, dynamic value)
        {
            SetDatarefValueAsync(await FindDatarefAsync(name), value);
        }

        public async Task SetDatarefValueAsync(Dataref dataref, dynamic value)
        {
            await (dataref.Value = value);
        }

        public async Task<dynamic?> GetDatarefValueAsync(string name)
        {
            return GetDatarefValueAsync(await FindDatarefAsync(name));
        }

        public async Task<dynamic?> GetDatarefValueAsync(Dataref dataref)
        {
            return await dataref.GetAsync();
        }

        public async Task<Dataref> SubscribeToDatarefAsync(string name, Action<Dataref>? onUpdate = null)
        {
            return await SubscribeToDatarefAsync(
                await FindDatarefAsync(name),
                onUpdate
            );
        }

        public async Task<Dataref> SubscribeToDatarefAsync(Dataref dataref, Action<Dataref>? onUpdate = null)
        {
            if (onUpdate != null)
                dataref.OnUpdate += onUpdate;

            if(_subscribedDatarefs.Contains(dataref))
            {
                return dataref;
            }

            await dataref.SubscribeAsync();
            _subscribedDatarefs.Add(dataref);
            if (dataref.Index == null)
            {
                if (_subscribedIndices.ContainsKey(dataref.Id))
                { 
                    return dataref;
                }

                _subscribedIndices.Add(dataref.Id, dataref);
                return dataref;
            }

            if (!_subscribedIndices.ContainsKey(dataref.Id))
            {
                _subscribedIndices.Add(dataref.Id, new SortedList<byte, Dataref>());
            }
            ((SortedList<byte, Dataref>)_subscribedIndices[dataref.Id]).Add(dataref.Index.Value, dataref);

            return dataref;
        }

        public async Task UnsuscribeFromDatarefAsync(Dataref dataref)
        {
            await dataref.UnsubscribeAsync();
            _subscribedDatarefs.Remove(dataref);

            if (dataref.Index == null)
            {
                _subscribedIndices.Remove(dataref.Id);
                return;
            }
            ((SortedList<byte, Dataref>)_subscribedIndices[dataref.Id]).Remove((byte)dataref.Index);
        }

        public async Task UnsuscribeFromAllDatarefs()
        {
            foreach(Dataref dataref in _subscribedDatarefs)
            {
                await UnsuscribeFromDatarefAsync(dataref);
            }
        }

        public async Task<Command> FindCommandAsync(string name)
        {
            if (!_foundCommands.ContainsKey(name))
            {
                Command command = await Command.FindAsync(name, this);
                _foundCommands[name] = command;

                return command;
            }

            return _foundCommands[name];
        }

        public async Task SendCommandOnceAsync(string name)
        {
            await SendCommandOnceAsync(await FindCommandAsync(name));
        }

        public async Task SendCommandOnceAsync(Command command)
        {
            await command.OnceAsync();
        }

        public async Task BeginCommandAsync(string name)
        {
            await BeginCommandAsync(await FindCommandAsync(name));
        }

        public async Task BeginCommandAsync(Command command)
        {
            await command.BeginAsync();
        }

        public async Task EndCommandAsync(string name)
        {
            await EndCommandAsync(await FindCommandAsync(name));
        }

        public async Task EndCommandAsync(Command command)
        {
            await command.EndAsync();
        }

        public async Task StopAsync()
        {
            await UnsuscribeFromAllDatarefs();
            await wsApi.StopAsync();
        }
    }
}
