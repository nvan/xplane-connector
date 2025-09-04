namespace nvan.XPlaneConnector
{
    public class Command
    {
        private Command() { } // Avoid parameterless construct

        public enum SendType
        {
            Once,
            Begin,
            End
        };

        private UInt64 _id;
        internal UInt64 Id
        {
            get => _id;
            set => _id = value;
        }

        private string _name;
        public string Name
        {
            get => _name;
        }

        internal XPlaneConnector connector;

        internal static async Task<Command> FindAsync(string name, XPlaneConnector connector)
        {
            Command command = new Command { _name = name, connector = connector };
            await connector.httpApi.FindCommand(command);

            return command;
        }

        public async Task BeginAsync()
        {
            await connector.wsApi.SendCommand(this, SendType.Begin);
        }

        public async Task EndAsync()
        {
            await connector.wsApi.SendCommand(this, SendType.End);
        }

        public async Task OnceAsync()
        {
            await connector.wsApi.SendCommand(this, SendType.Once);
        }
    }
}
