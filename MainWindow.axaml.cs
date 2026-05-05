using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using NetworkAnalyzer.Models;

namespace NetworkAnalyzer;

public partial class MainWindow : Window
{
    private readonly List<NetworkInterfaceInfo> _interfaces = new();
    private readonly ObservableCollection<string> _urlHistory = new();
    private Uri? _currentUri;
    private bool _suppressHistoryEvent;

    public MainWindow()
    {
        InitializeComponent();
        HistoryListBox.ItemsSource = _urlHistory;
        LoadNetworkInterfaces();
    }

    // ===== TAB 1: NETWORK INTERFACES =====

    private void LoadNetworkInterfaces()
    {
        _interfaces.Clear();

        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            var info = new NetworkInterfaceInfo
            {
                Name = nic.Name,
                Description = nic.Description,
                MacAddress = FormatMac(nic.GetPhysicalAddress().ToString()),
                Status = TranslateStatus(nic.OperationalStatus),
                Speed = nic.Speed > 0 ? $"{nic.Speed / 1_000_000} Мбит/с" : "N/A",
                InterfaceType = TranslateInterfaceType(nic.NetworkInterfaceType)
            };

            var ipv4 = nic.GetIPProperties().UnicastAddresses
                .FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork);

            if (ipv4 != null)
            {
                info.IpAddress = ipv4.Address.ToString();
                info.SubnetMask = ipv4.IPv4Mask?.ToString() ?? "N/A";
            }

            _interfaces.Add(info);
        }

        InterfaceListBox.ItemsSource = null;
        InterfaceListBox.ItemsSource = _interfaces.Select(i => i.Name).ToList();
    }

    private void InterfaceListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        var idx = InterfaceListBox.SelectedIndex;
        if (idx < 0 || idx >= _interfaces.Count) return;

        var info = _interfaces[idx];
        TbIfName.Text = info.Name;
        TbIfDesc.Text = info.Description;
        TbIfIp.Text = info.IpAddress;
        TbIfSubnet.Text = info.SubnetMask;
        TbIfMac.Text = info.MacAddress;
        TbIfStatus.Text = info.Status;
        TbIfSpeed.Text = info.Speed;
        TbIfType.Text = info.InterfaceType;
    }

    private void RefreshButton_Click(object? sender, RoutedEventArgs e) =>
        LoadNetworkInterfaces();

    // ===== TAB 2: URL ANALYZER =====

    private void AnalyzeButton_Click(object? sender, RoutedEventArgs e) =>
        AnalyzeUrl(UrlTextBox.Text ?? "");

    private void UrlTextBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            AnalyzeUrl(UrlTextBox.Text ?? "");
    }

    private void AnalyzeUrl(string input)
    {
        ClearUrlResults();

        if (string.IsNullOrWhiteSpace(input)) return;

        if (!Uri.TryCreate(input.Trim(), UriKind.Absolute, out var uri))
        {
            TbScheme.Text = "Ошибка: некорректный URL";
            return;
        }

        _currentUri = uri;

        TbScheme.Text = uri.Scheme;
        TbHost.Text = uri.Host;
        TbPort.Text = uri.IsDefaultPort
            ? $"{uri.Port} (по умолчанию для {uri.Scheme})"
            : uri.Port.ToString();
        TbPath.Text = uri.AbsolutePath;
        TbQuery.Text = string.IsNullOrEmpty(uri.Query) ? "(нет)" : uri.Query;
        TbFragment.Text = string.IsNullOrEmpty(uri.Fragment) ? "(нет)" : uri.Fragment;

        var trimmed = input.Trim();
        if (!_urlHistory.Contains(trimmed))
        {
            _suppressHistoryEvent = true;
            _urlHistory.Insert(0, trimmed);
            if (_urlHistory.Count > 20) _urlHistory.RemoveAt(_urlHistory.Count - 1);
            _suppressHistoryEvent = false;
        }
    }

    private async void PingButton_Click(object? sender, RoutedEventArgs e)
    {
        if (_currentUri == null) { TbPingResult.Text = "Сначала введите URL"; return; }

        TbPingResult.Text = "Проверка...";
        PingButton.IsEnabled = false;
        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(_currentUri.Host, 3000);
            TbPingResult.Text = reply.Status == IPStatus.Success
                ? $"Доступен ({reply.RoundtripTime} мс)"
                : $"Недоступен ({reply.Status})";
        }
        catch (Exception ex)
        {
            TbPingResult.Text = $"Ошибка: {ex.Message}";
        }
        finally
        {
            PingButton.IsEnabled = true;
        }
    }

    private async void DnsButton_Click(object? sender, RoutedEventArgs e)
    {
        if (_currentUri == null) { TbDnsResult.Text = "Сначала введите URL"; return; }

        TbDnsResult.Text = "Запрос...";
        DnsButton.IsEnabled = false;
        try
        {
            var entry = await Dns.GetHostEntryAsync(_currentUri.Host);
            var addresses = string.Join(", ", entry.AddressList.Select(a => a.ToString()));
            TbDnsResult.Text = $"{entry.HostName}: {addresses}";
        }
        catch (Exception ex)
        {
            TbDnsResult.Text = $"Ошибка: {ex.Message}";
        }
        finally
        {
            DnsButton.IsEnabled = true;
        }
    }

    private async void AddressTypeButton_Click(object? sender, RoutedEventArgs e)
    {
        if (_currentUri == null) { TbAddrTypeResult.Text = "Сначала введите URL"; return; }

        AddrTypeButton.IsEnabled = false;
        try
        {
            IPAddress? address;
            if (!IPAddress.TryParse(_currentUri.Host, out address))
            {
                var entry = await Dns.GetHostEntryAsync(_currentUri.Host);
                address = entry.AddressList
                    .FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork)
                    ?? entry.AddressList.FirstOrDefault();
            }

            TbAddrTypeResult.Text = address == null
                ? "Не удалось определить IP"
                : GetAddressType(address);
        }
        catch (Exception ex)
        {
            TbAddrTypeResult.Text = $"Ошибка: {ex.Message}";
        }
        finally
        {
            AddrTypeButton.IsEnabled = true;
        }
    }

    private void HistoryListBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppressHistoryEvent) return;
        if (HistoryListBox.SelectedItem is string url)
        {
            UrlTextBox.Text = url;
            AnalyzeUrl(url);
        }
    }

    private void ClearHistoryButton_Click(object? sender, RoutedEventArgs e)
    {
        _urlHistory.Clear();
        _currentUri = null;
    }

    private void ClearUrlResults()
    {
        TbScheme.Text = "";
        TbHost.Text = "";
        TbPort.Text = "";
        TbPath.Text = "";
        TbQuery.Text = "";
        TbFragment.Text = "";
        TbPingResult.Text = "";
        TbDnsResult.Text = "";
        TbAddrTypeResult.Text = "";
        _currentUri = null;
    }

    // ===== HELPERS =====

    private static string FormatMac(string raw)
    {
        if (string.IsNullOrEmpty(raw) || raw.Length % 2 != 0) return string.IsNullOrEmpty(raw) ? "N/A" : raw;
        return string.Join(":", Enumerable.Range(0, raw.Length / 2)
            .Select(i => raw.Substring(i * 2, 2)));
    }

    private static string TranslateStatus(OperationalStatus status) => status switch
    {
        OperationalStatus.Up => "Подключён",
        OperationalStatus.Down => "Отключён",
        OperationalStatus.Testing => "Тестирование",
        OperationalStatus.Dormant => "Спящий",
        OperationalStatus.NotPresent => "Отсутствует",
        OperationalStatus.LowerLayerDown => "Нижний уровень отключён",
        _ => status.ToString()
    };

    private static string TranslateInterfaceType(NetworkInterfaceType type) => type switch
    {
        NetworkInterfaceType.Ethernet => "Ethernet",
        NetworkInterfaceType.Wireless80211 => "Wi-Fi (802.11)",
        NetworkInterfaceType.Loopback => "Loopback (петлевой)",
        NetworkInterfaceType.Tunnel => "Туннель",
        NetworkInterfaceType.Ppp => "PPP",
        NetworkInterfaceType.Slip => "SLIP",
        _ => type.ToString()
    };

    private static string GetAddressType(IPAddress address)
    {
        if (IPAddress.IsLoopback(address))
            return "Loopback (петлевой)";

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (address.IsIPv6LinkLocal) return "Локальный (link-local IPv6)";
            if (address.IsIPv6SiteLocal) return "Локальный (site-local IPv6)";
            return "Публичный (IPv6)";
        }

        var b = address.GetAddressBytes();
        if (b[0] == 10)
            return "Приватный / Локальный (10.x.x.x)";
        if (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
            return "Приватный / Локальный (172.16–31.x.x)";
        if (b[0] == 192 && b[1] == 168)
            return "Приватный / Локальный (192.168.x.x)";
        if (b[0] == 169 && b[1] == 254)
            return "APIPA (нет DHCP, автоконфигурация)";

        return "Публичный";
    }
}
