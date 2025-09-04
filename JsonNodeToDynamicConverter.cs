using System.Text.Json.Nodes;

namespace nvan.XPlaneConnector
{
    internal class JsonNodeToDynamicConverter
    {
        internal static dynamic Convert(JsonNode node)
        {
            if (node == null || node is not JsonValue value)
            {
                return null;
            }

            var obj = value.GetValue<object>();

            if (obj is decimal d) return (float)d;

            if (obj is long l && l <= int.MaxValue && l >= int.MinValue) return (int)l;

            return obj;
        }
    }
}
