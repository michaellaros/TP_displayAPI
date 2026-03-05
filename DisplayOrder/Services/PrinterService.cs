using DisplayOrder.Models;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Xml.Linq;
using NLog;
using DisplayOrder.Interfaces;

namespace DisplayOrder.Services
{
    public class PrinterService
    {
        private IConfiguration _configuration;
        private IDatabaseService _database;
        private static readonly Logger logger = LogManager.GetCurrentClassLogger();

        private bool EnablePrint => _configuration.GetSection("PrinterConfig").GetValue<bool>("EnablePrint");
        private string PrinterIP => _configuration.GetSection("PrinterConfig").GetValue<string>("PrinterIP");
        private int PrinterPort => _configuration.GetSection("PrinterConfig").GetValue<int>("PrinterPort");
        private string ReceiptTemplate => _configuration.GetSection("PrinterConfig").GetValue<string>("ReceiptTemplate");
        public PrinterService(IConfiguration configuration, IDatabaseService database)
        {
            _configuration = configuration;
            _database = database;
        }
       
        public void PrintOrder(POST_OrderModel order, string orderNumber,string? printer = null)
        {
            if (!EnablePrint)
            {
                return;
            }
            List<string> ids = new List<string>();
            order.order.ForEach(item =>
            {
                ids.Add(item.id.ToString());
                item.option.ForEach(option =>
                {
                    ids.Add(option.id.ToString());
                });
            });
            Dictionary<string, string> names = _database.GetItemNames(ids, "EN");
            string printerLine = string.IsNullOrEmpty(printer) ? string.Empty : $"<Line Attribute=\"bold\">Printer: {printer}</Line>";
            string orderLines = string.Empty;
            int charPerItemName = 37;
            bool flg_separateLine = true;
            order.order.ForEach(item =>
            {
                orderLines +=  @$"<Line></Line>";
                                //<Line>{item.barcode}</Line>";
                var itemName = string.IsNullOrEmpty(item.name) ? names[item.id.ToString()] : item.name;
                itemName = @$"{itemName}{(item.quantity == 0 || item.quantity == 1 ? "" : $"({item.quantity})")}".PadRight(charPerItemName);
                itemName = itemName.Length > charPerItemName ? $"{itemName.Substring(0, charPerItemName - 3)}..." : itemName;
                //var itemPrice = $"{(item.lTaCreateNmbr != null ? taInfo.TransactionLines.Find(line => line.lTaCreateNmbr == item.lTaCreateNmbr).LineAmount.ToString("0.00").Replace(".", ",") : "")}".PadLeft(7);
                orderLines += @$"<Line>{itemName}</Line>";
                item.option.ForEach(option =>
                {
                    var optionName = string.IsNullOrEmpty( option.name) ? names[option.id.ToString()] : option.name;
                     optionName = @$" -{optionName}{(option.quantity == 0 || option.quantity == 1 ? "" : $"({(int)option.quantity})")}".PadRight(charPerItemName);
                    optionName = optionName.Length > charPerItemName ? $"{optionName.Substring(0, charPerItemName - 3)}..." : optionName;
                    //var optionPrice = $"{(option.lTaCreateNmbr != null ? taInfo.TransactionLines.Find(line => line.lTaCreateNmbr == option.lTaCreateNmbr).LineAmount.ToString("0.00").Replace(".", ",") : "")}".PadLeft(7);
                    orderLines += @$"<Line>{optionName}</Line>";
                });
            });

            int itemCount = order.order.Count;
            /*order.order.ForEach(order =>
            {
                order.option.ForEach(option =>
                {

                    itemCount += (int)((option.quantity == 0 ? 1 : option.quantity) * order.quantity);

                });

                itemCount += (int)order.quantity;
            }
            );*/


            var xx = ReceiptTemplate
                    .Replace("##ORDERNUMBER##", orderNumber)
                    .Replace("##PRINTERLINE##", printerLine)
                    .Replace("##ORDERLINES##", orderLines)
                    .Replace("##ITEMCOUNT##", itemCount.ToString())
                    .Replace("##DATE##", DateTime.Now.ToString("dd-MM-yyyy HH:mm"))
                    .ReplaceLineEndings("");
            xx = $@"{xx}
";

            IPAddress serviceIpAddress = new IPAddress(IPAddress.Parse(PrinterIP).GetAddressBytes());
            IPEndPoint ipEndPoint = new IPEndPoint(serviceIpAddress, PrinterPort);
            using Socket client = new(ipEndPoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp);

            client.SendTimeout = 5000;
            client.ReceiveTimeout = 5000;

            client.Connect(ipEndPoint);

            client.Send(Encoding.UTF8.GetBytes(xx));
            var buffer = new byte[1_024];
            var received = client.Receive(buffer, SocketFlags.None);
            client.Dispose();
            string response = Encoding.UTF8.GetString(buffer, 0, received);
            XDocument xml = XDocument.Parse(response);
            string errorCode = xml.Descendants($"ErrorCode").First().Value;
            if (errorCode != "0")
            {
                logger.Warn($"Error during print: {response}");
                string errorDesc = xml.Descendants($"ErrorDesc").First().Value;
                throw new Exception(errorDesc);

            }
        }

        public void PrintOrder(MultiPrinterOrderModel order, string orderNumber, string? printer = null)
        {
            if (!EnablePrint)
            {
                return;
            }
            List<string> ids = new List<string>();
            order.order.ForEach(item =>
            {
                ids.Add(item.id.ToString());
                item.option.ForEach(option =>
                {
                    ids.Add(option.id.ToString());
                });
            });
            Dictionary<string, string> names = _database.GetItemNames(ids, "EN");
            string printerLine = string.IsNullOrEmpty(printer) ? string.Empty : $"<Line Attribute=\"bold\">Printer: {printer}</Line>";
            string orderLines = string.Empty;
            int charPerItemName = 37;
            bool flg_separateLine = true;
            order.order.ForEach(item =>
            {
                if (flg_separateLine && item.printers[0] != printer)
                {
                    orderLines += @$"<Line/><Line>{"".PadRight(charPerItemName, '-')}</Line><Line/>";
                    flg_separateLine = false;
                }
                else
                {

                    orderLines += @$"<Line></Line>";
                }
                //<Line>{item.barcode}</Line>";
                var itemName = string.IsNullOrEmpty(item.name) ? names[item.id.ToString()] : item.name;
                itemName = @$"{itemName}{(item.quantity == 0 || item.quantity == 1 ? "" : $"({(int)item.quantity})")}".PadRight(charPerItemName);
                itemName = itemName.Length > charPerItemName ? $"{itemName.Substring(0, charPerItemName - 3)}..." : itemName;
                //var itemPrice = $"{(item.lTaCreateNmbr != null ? taInfo.TransactionLines.Find(line => line.lTaCreateNmbr == item.lTaCreateNmbr).LineAmount.ToString("0.00").Replace(".", ",") : "")}".PadLeft(7);
                orderLines += @$"<Line>{itemName}</Line>";
                item.option.ForEach(option =>
                {
                    var optionName = string.IsNullOrEmpty(option.name) ? names[option.id.ToString()] : option.name;
                    optionName = @$" -{optionName}{(option.quantity == 0 || option.quantity == 1 ? "" : $"({(int)option.quantity})")}".PadRight(charPerItemName);
                    optionName = optionName.Length > charPerItemName ? $"{optionName.Substring(0, charPerItemName - 3)}..." : optionName;
                    //var optionPrice = $"{(option.lTaCreateNmbr != null ? taInfo.TransactionLines.Find(line => line.lTaCreateNmbr == option.lTaCreateNmbr).LineAmount.ToString("0.00").Replace(".", ",") : "")}".PadLeft(7);
                    orderLines += @$"<Line>{optionName}</Line>";
                });
            });

            int itemCount = 0;
            order.order.ForEach(order =>
            {
                //order.option.ForEach(option =>
                //{

                //    itemCount += (int)((option.quantity == 0 ? 1 : option.quantity) * order.quantity);

                //});

                itemCount += (int)order.quantity;
            }
            );


            var xx = ReceiptTemplate
                    .Replace("##ORDERNUMBER##", orderNumber)
                    .Replace("##PRINTERLINE##", printerLine)
                    .Replace("##ORDERLINES##", orderLines)
                    .Replace("##ITEMCOUNT##", itemCount.ToString())
                    .Replace("##DATE##", DateTime.Now.ToString("dd-MM-yyyy HH:mm"))
                    .ReplaceLineEndings("");
            xx = $@"{xx}
";

            IPAddress serviceIpAddress = new IPAddress(IPAddress.Parse(PrinterIP).GetAddressBytes());
            IPEndPoint ipEndPoint = new IPEndPoint(serviceIpAddress, PrinterPort);
            using Socket client = new(ipEndPoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp);

            client.SendTimeout = 5000;
            client.ReceiveTimeout = 5000;

            client.Connect(ipEndPoint);

            client.Send(Encoding.UTF8.GetBytes(xx));
            var buffer = new byte[1_024];
            var received = client.Receive(buffer, SocketFlags.None);
            client.Dispose();
            string response = Encoding.UTF8.GetString(buffer, 0, received);
            XDocument xml = XDocument.Parse(response);
            string errorCode = xml.Descendants($"ErrorCode").First().Value;
            if (errorCode != "0")
            {
                logger.Warn($"Error during print: {response}");
                string errorDesc = xml.Descendants($"ErrorDesc").First().Value;
                throw new Exception(errorDesc);

            }
        }

        public void PrintOrderMultiPrinter(MultiPrinterOrderModel order, string orderNumber)
        {
            if (!EnablePrint)
            {
                return;
            }

            Dictionary<string, MultiPrinterOrderModel> printerOrders = new Dictionary<string, MultiPrinterOrderModel>();
            order.order.ForEach(item =>
            {
                var printer = item.printers[0];
                
                if (!printerOrders.ContainsKey(printer))
                {
                    printerOrders[printer] = new MultiPrinterOrderModel()
                    {
                        order = new List<MultiPrinterItemModel>(),
                        Cod_Consumation = order.Cod_Consumation,
                        kioskId = order.kioskId
                    };
                }
                printerOrders[printer].order.Add(item);
            });
            order.order.ForEach(item =>
            {
                item.printers.Skip(1).ToList().ForEach(printer =>
                {
                    if (printerOrders.ContainsKey(printer))
                    {
                        printerOrders[printer].order.Add(item);
                    }
                   
                });
            });
            foreach (var printer in printerOrders.Keys)
            {
                PrintOrder(printerOrders[printer], orderNumber,printer);
            }

//            List<string> ids = new List<string>();
//            order.order.ForEach(item =>
//            {
//                ids.Add(item.id.ToString());
//                item.option.ForEach(option =>
//                {
//                    ids.Add(option.id.ToString());
//                });
//            });
//            Dictionary<string, string> names = _database.GetItemNames(ids, "EN");

//            string orderLines = string.Empty;
//            int charPerItemName = 37;
//            order.order.ForEach(item =>
//            {
//                orderLines += @$"<Line></Line>";
//                //<Line>{item.barcode}</Line>";
//                var itemName = @$"{names[item.id.ToString()]}{(item.quantity == 0 || item.quantity == 1 ? "" : $"({item.quantity})")}".PadRight(charPerItemName);
//                itemName = itemName.Length > charPerItemName ? $"{itemName.Substring(0, charPerItemName - 3)}..." : itemName;
//                //var itemPrice = $"{(item.lTaCreateNmbr != null ? taInfo.TransactionLines.Find(line => line.lTaCreateNmbr == item.lTaCreateNmbr).LineAmount.ToString("0.00").Replace(".", ",") : "")}".PadLeft(7);
//                orderLines += @$"<Line>{itemName}</Line>";
//                item.option.ForEach(option =>
//                {
//                    var optionName = @$" -{names[option.id.ToString()]}{(option.quantity == 0 || option.quantity == 1 ? "" : $"({option.quantity})")}".PadRight(charPerItemName);
//                    optionName = optionName.Length > charPerItemName ? $"{optionName.Substring(0, charPerItemName - 3)}..." : optionName;
//                    //var optionPrice = $"{(option.lTaCreateNmbr != null ? taInfo.TransactionLines.Find(line => line.lTaCreateNmbr == option.lTaCreateNmbr).LineAmount.ToString("0.00").Replace(".", ",") : "")}".PadLeft(7);
//                    orderLines += @$"<Line>{optionName}</Line>";
//                });
//            });

//            int itemCount = 0;
//            order.order.ForEach(order =>
//            {
//                order.option.ForEach(option =>
//                {

//                    itemCount += (int)((option.quantity == 0 ? 1 : option.quantity) * order.quantity);

//                });

//                itemCount += (int)order.quantity;
//            }
//            );


//            var xx = ReceiptTemplate
//                    .Replace("##ORDERNUMBER##", orderNumber)
//                    .Replace("##ORDERLINES##", orderLines)
//                    .Replace("##ITEMCOUNT##", itemCount.ToString())
//                    .Replace("##DATE##", DateTime.Now.ToString("dd-MM-yyyy HH:mm"))
//                    .ReplaceLineEndings("");
//            xx = $@"{xx}
//";

//            IPAddress serviceIpAddress = new IPAddress(IPAddress.Parse(PrinterIP).GetAddressBytes());
//            IPEndPoint ipEndPoint = new IPEndPoint(serviceIpAddress, PrinterPort);
//            using Socket client = new(ipEndPoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp);

//            client.SendTimeout = 5000;
//            client.ReceiveTimeout = 5000;

//            client.Connect(ipEndPoint);

//            client.Send(Encoding.UTF8.GetBytes(xx));
//            var buffer = new byte[1_024];
//            var received = client.Receive(buffer, SocketFlags.None);
//            client.Dispose();
//            string response = Encoding.UTF8.GetString(buffer, 0, received);
//            XDocument xml = XDocument.Parse(response);
//            string errorCode = xml.Descendants($"ErrorCode").First().Value;
//            if (errorCode != "0")
//            {
//                logger.Warn($"Error during print: {response}");
//                string errorDesc = xml.Descendants($"ErrorDesc").First().Value;
//                throw new Exception(errorDesc);

//            }
        }

        public void PrintXMLOrder(string xmlOrder)
        {
            var xx = xmlOrder
                    .ReplaceLineEndings("");
            xx = $@"{xx}
";

            IPAddress serviceIpAddress = new IPAddress(IPAddress.Parse(PrinterIP).GetAddressBytes());
            IPEndPoint ipEndPoint = new IPEndPoint(serviceIpAddress, PrinterPort);
            using Socket client = new(ipEndPoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp);

            client.SendTimeout = 5000;
            client.ReceiveTimeout = 5000;

            client.Connect(ipEndPoint);

            client.Send(Encoding.UTF8.GetBytes(xx));
            var buffer = new byte[1_024];
            var received = client.Receive(buffer, SocketFlags.None);
            client.Dispose();
            string response = Encoding.UTF8.GetString(buffer, 0, received);
            XDocument xml = XDocument.Parse(response);
            string errorCode = xml.Descendants($"ErrorCode").First().Value;
            if (errorCode != "0")
            {
                logger.Warn($"Error during print: {response}");
                string errorDesc = xml.Descendants($"ErrorDesc").First().Value;
                throw new Exception(errorDesc);

            }
        }
        /*
      public void PrintOrder(OrderModel order, string orderNumber, SimpleTransactionRequest taInfo, string language, SimpleTransactionResponse? ikeaFamilyResponse)
      {
          List<string> ids = new List<string>();
          order.order.ForEach(item =>
          {
              ids.Add(item.id);
              item.option.ForEach(option =>
              {
                  ids.Add(option.id);
              });
          });
          Dictionary<string, string> names = _database.GetItemNames(ids, language);

          string orderLines = string.Empty;
          int charPerItemName = 37;
          order.order.ForEach(item =>
          {
              orderLines += @$"<Line></Line>
                              <Line>{item.barcode}</Line>";
              var itemName = @$"{names[item.id]}{(item.quantity == 0 || item.quantity == 1 ? "" : $"({item.quantity})")}".PadRight(charPerItemName);
              itemName = itemName.Length > charPerItemName ? $"{itemName.Substring(0, charPerItemName - 3)}..." : itemName;
              var itemPrice = $"{(item.lTaCreateNmbr != null ? taInfo.TransactionLines.Find(line => line.lTaCreateNmbr == item.lTaCreateNmbr).LineAmount.ToString("0.00").Replace(".", ",") : "")}".PadLeft(7);
              orderLines += @$"<Line>{itemName}{itemPrice}</Line>";
              item.option.ForEach(option =>
              {
                  var optionName = @$" -{names[option.id]}{(option.quantity == 0 || option.quantity == 1 ? "" : $"({option.quantity})")}".PadRight(charPerItemName);
                  optionName = optionName.Length > charPerItemName ? $"{optionName.Substring(0, charPerItemName - 3)}..." : optionName;
                  var optionPrice = $"{(option.lTaCreateNmbr != null ? taInfo.TransactionLines.Find(line => line.lTaCreateNmbr == option.lTaCreateNmbr).LineAmount.ToString("0.00").Replace(".", ",") : "")}".PadLeft(7);
                  orderLines += @$"<Line>{optionName}{optionPrice}</Line>";
              });
          });

          string loyaltyLines = ikeaFamilyResponse != null ? _configuration.GetSection(language).GetValue<string>("IKEA-FAMILY")
                                      .Replace("##LOYALTYNUMBER##", ikeaFamilyResponse.LoyaltyNumber)
                                      .Replace("##AWARDEDPOINTS##", ikeaFamilyResponse.EarnedPoints)
                                      .Replace("##CURRENTBALANCE##", ikeaFamilyResponse.PointBalance) : "";

          int itemCount = 0;
          order.order.ForEach(order =>
          {
              order.option.ForEach(option =>
              {

                  itemCount += (option.quantity == 0 ? 1 : option.quantity) * order.quantity;

              });

              itemCount += order.quantity;
          }
          );

          string taxLines = "<Line></Line>";
          taInfo.VatGroups.ForEach((tax) =>
          {
              taxLines = $"{taxLines}<Line>{_configuration.GetSection(language).GetValue<string>("VAT")} ({tax.Percentage.Remove(tax.Percentage.IndexOf(".") + 2)}%){tax.Total.ToString("0.00").Replace(".", ",").PadLeft(33)}</Line>";
          });

          var xx = _configuration.GetSection(language).GetValue<string>("RECEIPT")
                  .Replace("##ORDERNUMBER##", orderNumber)
                  .Replace("##ORDERLINES##", orderLines)
                  .Replace("##ITEMCOUNT##", itemCount.ToString())
                  .Replace("##TOTAL##", taInfo.Amount.ToString("0.00").Replace(".", ",").PadLeft(language == "EN" ? 15 : 14))
                  .Replace("##VATLINES##", taxLines)
                  .Replace("##LOYALTYLINES##", loyaltyLines)
                  .Replace("##DATE##", DateTime.Now.ToString("dd-MM-yyyy HH:mm"))
                  .ReplaceLineEndings("");
          xx = $@"{xx}
";

          IPAddress serviceIpAddress = new IPAddress(IPAddress.Parse(printerIP).GetAddressBytes());
          IPEndPoint ipEndPoint = new IPEndPoint(serviceIpAddress, 21968);
          using Socket client = new(ipEndPoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp);

          client.SendTimeout = 5000;
          client.ReceiveTimeout = 5000;

          client.Connect(ipEndPoint);

          client.Send(Encoding.UTF8.GetBytes(xx));
          var buffer = new byte[1_024];
          var received = client.Receive(buffer, SocketFlags.None);
          client.Dispose();
          string response = Encoding.UTF8.GetString(buffer, 0, received);
          XDocument xml = XDocument.Parse(response);
          string errorCode = xml.Descendants($"ErrorCode").First().Value;
          if (errorCode != "0")
          {
              logger.Warn($"Error during print: {response}");
              string errorDesc = xml.Descendants($"ErrorDesc").First().Value;
              throw new Exception(errorDesc);

          }
      }
      */

        public void IsPrinterReady()
        {

            var xx = @$"<Request>
                      <Device>POSPrinter</Device>
                     <Status> </Status>
                    </Request>".ReplaceLineEndings("");
            xx = $@"{xx}
";
            XDocument xml;

            try
            {
                IPAddress serviceIpAddress = new IPAddress(IPAddress.Parse(PrinterIP).GetAddressBytes());
                IPEndPoint ipEndPoint = new IPEndPoint(serviceIpAddress, PrinterPort);
                using Socket client = new(ipEndPoint.AddressFamily, SocketType.Stream, ProtocolType.Tcp);

                client.SendTimeout = 15000;
                client.ReceiveTimeout = 15000;

                client.Connect(ipEndPoint);
                client.Send(Encoding.UTF8.GetBytes(xx));

                var buffer = new byte[1_024];
                var received = client.Receive(buffer, SocketFlags.None);
                client.Dispose();
                string response = Encoding.UTF8.GetString(buffer, 0, received);
                xml = XDocument.Parse(response);


            }
            catch (Exception e)
            {

                logger.Error($"Printer Check Health error: {e.Message}");
                throw new Exception("Printer not reacheable!");
            }


            string errorCode = xml.Descendants($"ErrorCode").First().Value;
            if (errorCode != "0")
            {
                logger.Warn($"Printer Check Health: {xml.ToString()}");
                string errorDesc = xml.Descendants($"ErrorDesc").First().Value;
                throw new Exception(errorDesc);

            }


        }
    }
}
