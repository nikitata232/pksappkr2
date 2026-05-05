namespace NetworkAnalyzer.Models;

public class NetworkInterfaceInfo
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string IpAddress { get; set; } = "N/A";
    public string SubnetMask { get; set; } = "N/A";
    public string MacAddress { get; set; } = "N/A";
    public string Status { get; set; } = "";
    public string Speed { get; set; } = "N/A";
    public string InterfaceType { get; set; } = "";
}
