using Deljeni;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace Client
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private Socket _tcpSocket;
        private Socket _udpSocket;

        private CancellationTokenSource _cts;
        private Task _receiveTask;

        private Sto _trenutniSto;

        public MainWindow()
        {
            InitializeComponent();
        }

        private void ConnectBtn_Click(object sender, RoutedEventArgs e)
        {
            IPAddress ip;
            int tcpPort;
            int udpPort;

            if (!IPAddress.TryParse(HostBox.Text, out ip) ||
                !int.TryParse(PortBox.Text, out tcpPort) ||
                !int.TryParse(UdpPortBox.Text, out udpPort))
            {
                MessageBox.Show("Neispravni podaci za povezivanje.");
                return;
            }

            try
            {
                _tcpSocket = new Socket(
                    AddressFamily.InterNetwork,
                    SocketType.Stream,
                    ProtocolType.Tcp);

                _tcpSocket.Connect(new IPEndPoint(ip, tcpPort));
                _tcpSocket.Blocking = false;

                _udpSocket = new Socket(
                    AddressFamily.InterNetwork,
                    SocketType.Dgram,
                    ProtocolType.Udp);

                _cts = new CancellationTokenSource();
                _receiveTask = Task.Run(() => ReceiveLoop(_cts.Token));

                ConnectBtn.IsEnabled = false;
                DisconnectBtn.IsEnabled = true;

                StatusText.Text = "Povezan";

                Log("Uspesno povezivanje sa serverom");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Greska pri povezivanju: " + ex.Message);
            }
        }
        private void DisconnectBtn_Click(object sender, RoutedEventArgs e)
        {
            Disconnect();
        }

        private void Disconnect()
        {
            if (_cts != null)
                _cts.Cancel();

            SafeClose(_tcpSocket);
            SafeClose(_udpSocket);

            _tcpSocket = null;
            _udpSocket = null;

            ConnectBtn.IsEnabled = true;
            DisconnectBtn.IsEnabled = false;

            StatusText.Text = "Diskonektovan";

            Log("Veza je prekinuta");
        }

        private static void SafeClose(Socket socket)
        {
            if (socket == null)
                return;

            try { socket.Shutdown(SocketShutdown.Both); }
            catch (Exception ex)
            {
                MessageBox.Show("Greska pri gasenju komunikacije: " + ex.Message);
            }

            try { socket.Close(); }
            catch (Exception ex)
            {
                MessageBox.Show("Greska pri zatvaranju socketa: " + ex.Message);
            }
        }

        private void LoginBtn_Click(object sender, RoutedEventArgs e)
        {
            int brojStola;
            int brojGostiju;

            if (!int.TryParse(TableBox.Text, out brojStola) ||
                !int.TryParse(GuestsBox.Text, out brojGostiju))
            {
                MessageBox.Show("Unesite ispravne podatke o stolu!");
                return;
            }

            _trenutniSto = new Sto(brojStola, brojGostiju);

            SendObject(_trenutniSto);
        }

        private void OrderBtn_Click(object sender, RoutedEventArgs e)
        {
            double cena;

            if (_trenutniSto == null)
            {
                MessageBox.Show("Prvo prijavite sto!");
                return;
            }

            if (!double.TryParse(PriceBox.Text, out cena))
            {
                MessageBox.Show("Unesite ispravnu cenu!");
                return;
            }

            string kategorija = ((ComboBoxItem)CategoryBox.SelectedItem).Content.ToString();

            Porudzbina porudzbina = new Porudzbina(
                ItemBox.Text,
                kategorija,
                cena);

            SendObject(porudzbina);
        }
        private void BillBtn_Click(object sender, RoutedEventArgs e)
        {
            SendObject("RACUN");
        }

        private void SendObject(object objekat)
        {
            if (_tcpSocket == null)
                return;

            try
            {
                byte[] podaci = Serijalizacija.Serijalizuj(objekat);

                List<Socket> checkWrite = new List<Socket>();
                List<Socket> checkError = new List<Socket>();

                checkWrite.Add(_tcpSocket);
                checkError.Add(_tcpSocket);

                Socket.Select(null, checkWrite, checkError, 1000000);

                if (checkError.Contains(_tcpSocket))
                {
                    Log("Greska na TCP uticnici!");
                    Disconnect();
                    return;
                }

                if (checkWrite.Contains(_tcpSocket))
                    _tcpSocket.Send(podaci);
            }
            catch (SocketException ex)
            {
                if (ex.SocketErrorCode != SocketError.WouldBlock)
                {
                    Log("Greska pri slanju: " + ex.Message);
                    Disconnect();
                }
            }
            catch (Exception ex)
            {
                Log("Greska pri slanju: " + ex.Message);
            }
        }

        private void ReceiveLoop(CancellationToken token)
        {
            byte[] buffer = new byte[4096];

            while (!token.IsCancellationRequested)
            {
                Socket socket = _tcpSocket;

                if (socket == null)
                    break;

                List<Socket> checkRead = new List<Socket>();
                List<Socket> checkError = new List<Socket>();

                checkRead.Add(socket);
                checkError.Add(socket);

                try
                {
                    Socket.Select(checkRead, null, checkError, 1000000);

                    if (checkError.Contains(socket))
                    {
                        Log("Greska na TCP uticnici!");
                        break;
                    }

                    if (checkRead.Contains(socket))
                    {
                        int brojBajtova = socket.Receive(buffer);

                        if (brojBajtova == 0)
                            break;

                        byte[] podaci = new byte[brojBajtova];
                        Array.Copy(buffer, podaci, brojBajtova);

                        object objekat = Serijalizacija.Deserijalizuj(podaci);

                        ObradiPoruku(objekat);
                    }
                }
                catch (SocketException ex)
                {
                    if (ex.SocketErrorCode != SocketError.WouldBlock)
                    {
                        Log("Greska na socketu: " + ex.Message);
                        break;
                    }
                }

                catch (ObjectDisposedException)
                {
                    break;
                }

                catch (Exception ex)
                {
                    Log("Greska pri prijemu: " + ex.Message);
                    break;
                }
            }

            Dispatcher.Invoke(() =>
            {
                if (_tcpSocket != null)
                    Disconnect();
            });
        }

        private void SendUdp()
        {
            if (_udpSocket == null || _trenutniSto == null)
                return;

            try
            {
                byte[] podaci = Serijalizacija.Serijalizuj(_trenutniSto);

                string host = "";
                int port = 0;

                Dispatcher.Invoke(() =>
                {
                    host = HostBox.Text;
                    port = int.Parse(UdpPortBox.Text);
                });

                IPAddress ip = IPAddress.Parse(host);

                EndPoint adresa = new IPEndPoint(ip, port);

                _udpSocket.SendTo(podaci, adresa);
            }
            catch (Exception ex)
            {
                Log("UDP greska: " + ex.Message);
            }
        }

        private void ObradiPoruku(object objekat)
        {
            if (objekat is string)
            {
                string poruka = (string)objekat;

                Log(poruka);

                if (poruka == "PRIJAVA_OK")
                {
                    _trenutniSto.Status = "Zauzet";
                    SendUdp();
                }
                else if (poruka == "PORUDZBINA_OK")
                {
                    Log("Porudzbina je primljena");
                }
            }
            else if (objekat is double)
            {
                double racun = (double)objekat;

                Dispatcher.Invoke(() =>
                {
                    BillText.Text = racun.ToString("0.00");
                });
            }
        }

        private void Log(string poruka)
        {
            Dispatcher.Invoke(() =>
            {
                LogBox.AppendText(
                    "[" + DateTime.Now.ToString("HH:mm:ss") + "] " +
                    poruka + Environment.NewLine);

                LogBox.ScrollToEnd();
            });
        }

        protected override void OnClosed(EventArgs e)
        {
            Disconnect();
            base.OnClosed(e);
        }

    }
}
