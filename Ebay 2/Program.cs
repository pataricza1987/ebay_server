using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Ebay_2
{
    class Product
    {
        string user;
        string name;
        string code;
        int currentPrice;

        public Product(string user, string name, string code, int currentPrice)
        {
            this.user = user;
            this.name = name;
            this.code = code;
            this.currentPrice = currentPrice;
        }

        public string User
        {
            get { return user; }
            set { user = value; }
        }

        public string Name
        {
            get { return name; }
            set { name = value; }
        }

        public string Code
        {
            get { return code; }
            set { code = value; }
        }

        public int CurrentPrice
        {
            get { return currentPrice; }
            set { currentPrice = value; }
        }
    }

    class Protocol
    {
        string user;
        static List<Product> products = new List<Product>();
        StreamReader reader;
        StreamWriter writer;
        TcpClient client;

        public Protocol(TcpClient client)
        {
            this.client = client;
            NetworkStream ns = client.GetStream();
            ns.ReadTimeout = 10_000;
            this.writer = new StreamWriter(ns, Encoding.UTF8);
            this.reader = new StreamReader(ns, Encoding.UTF8);
        }

        public void KliensKomm()
        {
            bool ok = true;
            writer.WriteLine("Felcsatlakoztál az ebayre");
            writer.Flush();

            while (ok)
            {
                try
                {
                    string data = reader.ReadLine();
                    string[] parts = data.Split('|');
                    string command = parts[0];

                    switch (command)
                    {
                        case "LOGIN":
                            Login(parts[1], parts[2]); break;
                        case "ADD":
                            Add(parts[1], parts[2], int.Parse(parts[3])); break;
                        case "LIST": List(); break;
                        case "BID":
                            Bid(parts[1], int.Parse(parts[2])); break;
                        case "BYE":
                            ok = false;
                            writer.WriteLine("Viszlát!");
                            break;
                        default:
                            writer.WriteLine("Hibás parancs tesó");
                            break;
                    }
                }
                catch (IOException ex)
                {
                    Console.WriteLine("A kliens bezárta a kapcsolatot");
                    client.Close();
                    break;
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Valami más error történt");
                    client.Close();
                    break;
                }
                writer.Flush();
            }
            Console.WriteLine("The client disconnected");
        }

        void Login(string name, string passw)
        {
            //if (name=="" && passw="")
            this.user = name;
            writer.WriteLine("OK|Succesfull login");

        }
        void Add(string code, string name, int price)
        {
            if (this.user == null)  //method can be called after login
            {
                writer.WriteLine("ERR|Log in, please");
            }
            else
            {
                lock (products)  // it is a shared resource
                {
                    int i = 0;
                    for (i = 0; i < products.Count && products[i].Code != code; i++) ; //an existing code???
                    if (i < products.Count)  //if it exists
                    {
                        writer.WriteLine("ERR|Already exists");
                    }
                    else
                    {
                        Product temp = new Product(user, name, code, price);
                        products.Add(temp); //we add it to the list
                        writer.WriteLine("OK");
                    }
                }
            }
        }
        void List()
        {
            writer.WriteLine("OK*");
            lock (products)
            {
                foreach (Product item in products)
                {
                    writer.WriteLine($"Code: {item.Code}, Name: {item.Name}, Price: {item.CurrentPrice}");
                }
            }
            writer.WriteLine("OK!");
        }

        void Bid(string code, int price)
        {
            if (user == null)
            {
                writer.WriteLine("ERR|Log in, please!"); //only after login
            }
            else
            {
                lock (products)
                {
                    int j = 0;
                    for (j = 0; j < products.Count && products[j].Code != code; j++) ;  //exisiting code?
                    if (j >= products.Count) //no, unknown product
                    {
                        writer.WriteLine("ERR|This code is not found");
                    }
                    else
                        if (products[j].CurrentPrice < price)  //the offere price is larger then the curr?
                    {
                        products[j].CurrentPrice = price;  //change it!
                        products[j].User = user;
                        writer.WriteLine("OK");
                    }
                    else
                        writer.WriteLine("ERR|Low price");
                }
            }
        }
    }

    internal class Program
    {
        static TcpListener tcpListener;

        public static void HandleListen(CancellationToken ct)
        {
            try
            {
                while (true)
                {
                    try
                    {
                        TcpClient client = tcpListener.AcceptTcpClient();
                        Protocol pr = new Protocol(client);
                        Thread t = new Thread(pr.KliensKomm);
                        t.IsBackground = true;
                        t.Start();
                    }
                    catch (SocketException ex)
                    {
                        if (ct.CanBeCanceled)
                        {
                            break;
                        }
                        throw;
                    }
                }
            }
            finally
            {
                tcpListener.Stop();
            }
        }
        static void Main(string[] args)
        {
            IPAddress ip = IPAddress.Parse(ConfigurationSettings.AppSettings["ip"]);
            int port = int.Parse(ConfigurationSettings.AppSettings["port"]);
            tcpListener = new TcpListener(ip, port);

            var cts = new CancellationTokenSource();

            Thread thread = new Thread(() => HandleListen(cts.Token));
            thread.IsBackground = true;
            thread.Start();

            Console.ReadKey();

            cts.Cancel();
            tcpListener.Stop();
            thread.Join();
        }
    }
}
