using Deljeni;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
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

namespace Server
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {

        private Socket _listener;
        private Socket _udpSocket;
        private Socket _tcpClient;
        private CancellationTokenSource _cts;
        private Task _serverTask;

        private readonly List<Porudzbina> _aktivnePorudzbine =
            new List<Porudzbina>();
        private readonly List<Osoblje> _osoblje =
            new List<Osoblje>();

        private readonly List<Sto> _stolovi = new List<Sto>();
        private Sto _trenutniSto;

        public MainWindow()
        {
            InitializeComponent();
        }

        private void StartBtn_Click(object sender, RoutedEventArgs e)
        {
            int tcpPort;
            int udpPort;

            if (!int.TryParse(PortBox.Text, out tcpPort) ||
                !int.TryParse(UdpPortBox.Text, out udpPort))
            {
                MessageBox.Show("Neispravni portovi!");
                return;
            }

            try
            {
                _listener = new Socket(
                    AddressFamily.InterNetwork,
                    SocketType.Stream,
                    ProtocolType.Tcp);

                _listener.Bind(new IPEndPoint(IPAddress.Any, tcpPort));
                _listener.Listen(10);
                _listener.Blocking = false;

                _udpSocket = new Socket(
                    AddressFamily.InterNetwork,
                    SocketType.Dgram,
                    ProtocolType.Udp);

                _udpSocket.Bind(new IPEndPoint(IPAddress.Any, udpPort));
                _udpSocket.Blocking = false;

                _cts = new CancellationTokenSource();
                _serverTask = Task.Run(() => ServerLoop(_cts.Token));

                StartBtn.IsEnabled = false;
                StopBtn.IsEnabled = true;
                StatusText.Text = "Pokrenut";

                Log("Server je pokrenut.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Greska pri pokretanju servera: " + ex.Message);
            }
        }

        private void StopBtn_Click(object sender, RoutedEventArgs e)
        {
            StopServer();
        }

        private void StopServer()
        {
            if (_cts != null)
                _cts.Cancel();

            SafeClose(_tcpClient);
            SafeClose(_listener);
            SafeClose(_udpSocket);

            _tcpClient = null;
            _listener = null;
            _udpSocket = null;

            StartBtn.IsEnabled = true;
            StopBtn.IsEnabled = false;
            StatusText.Text = "Zaustavljen";

            Log("Server je zaustavljen");
        }


        private void ServerLoop(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    Socket listener = _listener;
                    Socket udp = _udpSocket;
                    Socket client = _tcpClient;

                    if (listener == null || udp == null)
                        break;

                    List<Socket> checkRead = new List<Socket>();

                    checkRead.Add(listener);
                    checkRead.Add(udp);

                    if (client != null)
                        checkRead.Add(client);

                    Socket.Select(checkRead, null, null, 1000000);

                    foreach (Socket socket in checkRead)
                    {
                        if (token.IsCancellationRequested)
                            break;

                        if (socket == listener)
                            AcceptClient();
                        else if (socket == udp)
                            ReceiveUdp();
                        else if (socket == client)
                            ReceiveFromClient(client);
                    }
                }
                
                catch (Exception ex)
                {
                    Log("Doslo je do greske: " + ex.Message);
                    continue;
                }
            }
        }

        private void AcceptClient()
        {
            try
            {
                Socket client = _listener.Accept();
                client.Blocking = false;

                if (_tcpClient != null)
                {
                    SafeClose(client);
                    return;
                }

                _tcpClient = client;

                Log("Povezan je novi klijent: " + client.RemoteEndPoint);
            }
            catch (SocketException ex)
            {
                if (ex.SocketErrorCode != SocketError.WouldBlock)
                    Log("Greska pri prihvatanju klijenta: " + ex.Message);
            }
        }

        private void ReceiveFromClient(Socket client)
        {
            byte[] buffer = new byte[4096];

            try
            {
                int brojBajtova = client.Receive(buffer);

                if (brojBajtova == 0)
                {
                    RemoveClient(client);
                    return;
                }

                byte[] podaci = new byte[brojBajtova];
                Array.Copy(buffer, podaci, brojBajtova);

                object objekat = Serijalizacija.Deserijalizuj(podaci);

                ObradiPoruku(client, objekat);
            }
            catch (SocketException ex)
            {
                if (ex.SocketErrorCode != SocketError.WouldBlock)
                {
                    Log("Greska pri prijemu: " + ex.Message);
                    RemoveClient(client);
                }
            }
            catch (Exception ex)
            {
                Log("Greska pri obradi poruke: " + ex.Message);
            }
        }

        private void ObradiPoruku(Socket client, object objekat)
        {
            if (objekat is Sto)
            {
                Sto sto = (Sto)objekat;

                _trenutniSto = sto;
                _stolovi.Add(sto);

                _osoblje.Add(new Osoblje("Konobar", "Zauzet"));

                SendObject(client, "PRIJAVA_OK");

                Log("Prijavljen sto broj " + sto.BrojStola);
            }
            else if (objekat is Porudzbina)
            {
                Porudzbina porudzbina = (Porudzbina)objekat;

                if (_trenutniSto == null)
                    return;

                _trenutniSto.ListaPorudzbina.Add(porudzbina);
                _aktivnePorudzbine.Add(porudzbina);

                SendObject(client, "PORUDZBINA_OK");

                Log("Primljena porudžbina: " + porudzbina.NazivArtikla);
            }
            else if (objekat is string && (string)objekat == "RACUN")
            {
                double racun = 0;

                if (_trenutniSto != null)
                {
                    foreach (Porudzbina p in _trenutniSto.ListaPorudzbina)
                        racun += p.Cena;
                }

                SendObject(client, racun);

                Log("Poslat račun: " + racun);
            }
        }

        private void SendObject(Socket client, object objekat)
        {
            try
            {
                byte[] podaci = Serijalizacija.Serijalizuj(objekat);

                List<Socket> checkWrite = new List<Socket>();
                List<Socket> checkError = new List<Socket>();

                checkWrite.Add(client);
                checkError.Add(client);

                Socket.Select(null, checkWrite, checkError, 1000000);

                if (checkError.Contains(client))
                {
                    RemoveClient(client);
                    return;
                }

                if (checkWrite.Contains(client))
                    client.Send(podaci);
            }
            catch (SocketException ex)
            {
                if (ex.SocketErrorCode != SocketError.WouldBlock)
                    RemoveClient(client);
            }
            catch (Exception ex)
            {
                Log("Greska pri slanju: " + ex.Message);
            }
        }

        private void ReceiveUdp()
        {
            byte[] buffer = new byte[4096];
            EndPoint udaljenaAdresa = new IPEndPoint(IPAddress.Any, 0);

            try
            {
                int brojBajtova = _udpSocket.ReceiveFrom(
                    buffer, ref udaljenaAdresa);

                byte[] podaci = new byte[brojBajtova];
                Array.Copy(buffer, podaci, brojBajtova);

                Sto primljeniSto = (Sto)Serijalizacija.Deserijalizuj(podaci);

                Sto postojeciSto = _stolovi.Find(
                    s => s.BrojStola == primljeniSto.BrojStola);

                if (postojeciSto != null)
                    postojeciSto.Status = primljeniSto.Status;

                Log("Primljena UDP promena stanja stola");
            }
            catch (SocketException ex)
            {
                if (ex.SocketErrorCode != SocketError.WouldBlock)
                    Log("UDP greska: " + ex.Message);
            }
            catch (Exception ex)
            {
                Log("Greska pri obradi UDP poruke: " + ex.Message);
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

        private void RemoveClient(Socket client)
        {
            if (client == _tcpClient)
                _tcpClient = null;

            SafeClose(client);

            Log("Klijent je diskonektovan");
        }

        protected override void OnClosed(EventArgs e)
        {
            StopServer();
            base.OnClosed(e);
        }

    }
}
