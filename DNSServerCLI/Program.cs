/*
 * Copyright (c) 2026-2027 GraphDefined GmbH <achim.friedland@graphdefined.com>
 * This file is part of DNSServerCLI <https://github.com/OpenChargingCloud/DNSServerCLI>
 *
 * Licensed under the Affero GPL license, Version 3.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *     http://www.gnu.org/licenses/agpl.html
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

#region Usings

using org.GraphDefined.Vanaheimr.Hermod;
using org.GraphDefined.Vanaheimr.Hermod.HTTP;

using cloud.charging.open.protocols.WWCP.Node;
using cloud.charging.open.protocols.WWCP.Node.CommandLine;
using cloud.charging.open.protocols.WWCP.Node.Configuration;

using cloud.charging.open.DNSServer.CommandLine;

#endregion

namespace cloud.charging.open.DNSServer
{

    /// <summary>
    /// One DNS server, with a prompt, until 'quit', Ctrl+C or SIGTERM.
    /// </summary>
    /// <remarks>
    /// What every kind of node's program does is the node's: the switches and
    /// the words -h explains them with, why it could not be set up or could not
    /// start, what goes into the certificate store, the banner and the prompt.
    /// What is left here is the name server's: the switches that say for one
    /// start what the "dnsServer" section says for every start, and what the
    /// banner says of DNS and its records.
    /// </remarks>
    public class Program
    {

        #region (private static) Usage

        /// <summary>
        /// What -h shows: every node's switches, in a DNS server's words, and
        /// the name server's own.
        /// </summary>
        private static readonly NodeUsage Usage = new (

            Program:               "DNSServerCLI",
            Kind:                  DNSServerNode.DNSServerKind,
            DefaultPort:           DNSServerNode.DefaultHTTPPort,
            FrontendSources:       "libs/DNSServer/DNSServer/Frontend",
            ConfigurationSays:     "where the name server, its records, the name servers and the groups of time servers of this " +
                                  $"DNS server live (default: {WWCPConfigFile.DefaultFileName} below the repository root). Without the file " +
                                   "it answers on the standard port with no record at all; the \"dnsServer\" section says otherwise - " +
                                   "see the README.",
            CertificateKinds:      DNSServerNode.CertificateKinds,
            Synopsis:              [ "[--dns-port <n>]", "[--listen <address>]", "[--no-udp | --no-tcp]", "[--dot]", "[--doh]", "[--forward]" ],
            AfterTheWebInterface: [
                .. NodeUsage.Wrap("The name server (compiled executable: cloud.charging.open.DNSServer) - each of these says for this start what " +
                                  "the \"dnsServer\" section of the configuration file says for every start:",
                                  "",
                                  ""),
                .. NodeUsage.Switch("--dns-port <n>",         $"the UDP and TCP port of DNS (default: {DNSServerSettings.DefaultDNSPort}). " +
                                                              "On Linux a port below 1024 takes CAP_NET_BIND_SERVICE; on Windows the DNS " +
                                                              "Client or ICS may hold 53 on some addresses."),
                .. NodeUsage.Switch("--listen <address>",     "the address DNS listens on (default: \"any\", every address of both " +
                                                              "families; \"::\" for IPv6 only, \"0.0.0.0\" for IPv4 only). Not --any, " +
                                                              "which is the web interface's."),
                .. NodeUsage.Switch("--no-udp",               "do not answer DNS over UDP."),
                .. NodeUsage.Switch("--no-tcp",               "do not answer DNS over TCP."),
                .. NodeUsage.Switch("--serve-link-local",     "answer unicast queries for .local and link-local reverse names from the " +
                                                              "configured zones and records instead of NXDOMAIN (RFC 6762 §22.1)."),
                .. NodeUsage.Switch("--forward",              "forward queries for names outside this server's zones and records to the " +
                                                              "node's upstream DNS client (split-horizon DNS, RFC 8499 §6)."),
                .. NodeUsage.Switch("--no-forward",           "answer only this server's own zones and records, even if \"forward\" is on."),
                .. NodeUsage.Switch("--forward-timeout <d>",  "how long upstream forwarding waits for an answer (e.g. 5s)."),
                .. NodeUsage.Switch("--dot / --no-dot",       $"answer DNS over TLS (DoT, RFC 7858; default port: {DNSDoTSettings.DefaultPort})."),
                .. NodeUsage.Switch("--dot-port <n>",         $"the TCP port of DNS over TLS (default: {DNSDoTSettings.DefaultPort})."),
                .. NodeUsage.Switch("--dot-cert <source>",    "the certificate for DoT: \"store\" (a TLS server identity for 'dot') or " +
                                                              "<fullchain.pem>[,<privkey.pem>]."),
                .. NodeUsage.Switch("--doh / --no-doh",       $"answer DNS over HTTPS (DoH, RFC 8484; default port: {DNSDoHSettings.DefaultPort})."),
                .. NodeUsage.Switch("--doh-port <n>",         $"the TCP port of DNS over HTTPS (default: {DNSDoHSettings.DefaultPort})."),
                .. NodeUsage.Switch("--doh-path <path>",      $"the URI path of DNS over HTTPS (default: {DNSDoHSettings.DefaultPath})."),
                .. NodeUsage.Switch("--doh-cert <source>",    "the certificate for DoH: \"store\" (a TLS server identity for 'doh') or " +
                                                              "<fullchain.pem>[,<privkey.pem>]."),
                .. NodeUsage.Switch("--rate-limit <rps>",     "enable per-prefix UDP Response Rate Limiting (RRL) at <rps> responses/s."),
                .. NodeUsage.Switch("--no-rate-limit",        "disable UDP Response Rate Limiting for this start."),
                .. NodeUsage.Switch("--rate-limit-slip <n>",  "every <n>-th throttled UDP query gets a truncated (TC=1) slip reply (0 drops all)."),
                .. NodeUsage.Switch("--max-tcp-connections <n>", "maximum concurrent incoming DNS TCP/DoT connections (0 = unlimited, default 256)."),
                .. NodeUsage.Switch("--dso / --no-dso",       "enable or disable DNS Stateful Operations (RFC 8490; enabled by default)."),
                .. NodeUsage.Switch("--dns-push / --no-dns-push", "enable or disable DNS Push Notifications (RFC 8765; enabled by default)."),
                .. NodeUsage.Switch("--dns-push-over-tcp",    "also allow DNS Push Notifications over plain TCP (RFC 8765 §5 test/local override)."),
                .. NodeUsage.Switch("--dns-push-proxy / --no-dns-push-proxy", "watch names outside local zones upstream via a shared DNS Push proxy."),
                .. NodeUsage.Switch("--dnssec-keys <dir>",    "directory where authoritative DNSSEC private signing keys are stored (default: dnssec/ beside configuration.json)."),
                "",
                .. NodeUsage.Wrap("Under systemd, --systemd-socket writes UDP and TCP of this port and address into the " +
                                  ".socket unit, and DNS answers on what systemd hands over - see docs/systemd.md.",
                                  "",
                                  ""),
                ""
            ]

        );

        #endregion

        #region (private static) WhatToDoAbout(Problem) / SwitchOf(Problem)

        /// <summary>
        /// The way past a port of the name server, in the words of whoever
        /// started it; null for the web interface's, which is every node's.
        /// </summary>
        private static String? WhatToDoAbout(PortUnavailableException Problem)

            => Problem.Whose == DNSServerNode.DNSUDPPort || Problem.Whose == DNSServerNode.DNSTCPPort
                   ? "Stop whatever has it - another name server, dnsmasq, systemd-resolved on Linux, the DNS server or ICS on " +
                     "Windows - or give DNS another port with --dns-port <number>, or one address with --listen <address>."
                   : Problem.Whose == DNSServerNode.DNSDOTPort
                         ? "Stop whatever holds the DoT port, or choose another with --dot-port <number>."
                         : Problem.Whose == DNSServerNode.DNSDOHPort
                               ? "Stop whatever holds the DoH port (e.g. another HTTPS server on 443), or choose another with --doh-port <number>."
                               : null;

        private static String? SwitchOf(PortUnavailableException Problem)

            => Problem.Whose == DNSServerNode.DNSUDPPort || Problem.Whose == DNSServerNode.DNSTCPPort
                   ? "--dns-port"
                   : Problem.Whose == DNSServerNode.DNSDOTPort
                         ? "--dot-port"
                         : Problem.Whose == DNSServerNode.DNSDOHPort
                               ? "--doh-port"
                               : null;

        #endregion

        #region (private static) BesideTheWebInterface(Node) / OfTheKind(Node)

        /// <summary>
        /// What the name server listens on, beside the web interface.
        /// </summary>
        private static IEnumerable<(String Label, String Value)> BesideTheWebInterface(DNSServerNode Node)
        {
            yield return ("DNS", Node.ListenersText());
        }

        /// <summary>
        /// What the name server answers with.
        /// </summary>
        private static IEnumerable<(String Label, String Value)> OfTheKind(DNSServerNode Node)
        {

            var records = Node.Records.All;

            yield return ("records", records.Count == 0
                                         ? $"none yet - '{ARecordsCommand.CommandName} add <name> <IPv4>' adds one"
                                         : $"{records.Count}: " + String.Join(", ", records.GroupBy (record => record.Type).
                                                                                            OrderBy (group  => group.Key.ToString()).
                                                                                            Select  (group  => $"{group.Count()} {group.Key}")));

            if (Node.Settings.Forward.Enabled)
                yield return ("forwarding", "enabled - names outside local zones and records are asked upstream");

        }

        #endregion


        #region (private static) DNSPortOf(Rest)

        /// <summary>
        /// The port DNS answers on, as the name server's own switches say it:
        /// --dns-port, 53 without it. For the unit --systemd-unit writes, before
        /// these switches are read for the start, which gives it the capability
        /// for a port below 1024 - unless a .socket unit binds the port for it.
        /// One a configuration file says instead is on the machine the unit is
        /// for, and not known here.
        /// </summary>
        private static IPPort? DNSPortOf(IReadOnlyList<String> Rest)
        {

            for (var i = 0; i + 1 < Rest.Count; i++)
                if (Rest[i] == "--dns-port" && UInt16.TryParse(Rest[i + 1], out var port) && port > 0)
                    return IPPort.Parse(port);

            return DNSServerSettings.DefaultDNSPort;

        }

        private static IEnumerable<IPPort?> PortsOf(IReadOnlyList<String> Rest)
        {

            if (!(Rest.Contains("--no-udp") && Rest.Contains("--no-tcp")))
                yield return DNSPortOf(Rest);

            if (Rest.Contains("--dot") && !Rest.Contains("--no-dot"))
            {
                IPPort dotPort = DNSDoTSettings.DefaultPort;
                for (var i = 0; i + 1 < Rest.Count; i++)
                    if (Rest[i] == "--dot-port" && UInt16.TryParse(Rest[i + 1], out var p) && p > 0)
                        dotPort = IPPort.Parse(p);
                yield return dotPort;
            }

            if (Rest.Contains("--doh") && !Rest.Contains("--no-doh"))
            {
                IPPort dohPort = DNSDoHSettings.DefaultPort;
                for (var i = 0; i + 1 < Rest.Count; i++)
                    if (Rest[i] == "--doh-port" && UInt16.TryParse(Rest[i + 1], out var p) && p > 0)
                        dohPort = IPPort.Parse(p);
                yield return dohPort;
            }

        }

        #endregion

        #region (private static) DNSListensOf(Rest)

        /// <summary>
        /// The sockets of DNS as lines of the .socket unit --systemd-socket
        /// writes: ListenDatagram= for UDP and ListenStream= for TCP, on the
        /// port of --dns-port and the address of --listen - every address
        /// without it, as DNS listens without it -, and none of what --no-udp
        /// and --no-tcp switch off. The node takes them by that port.
        /// </summary>
        /// <param name="Rest">The name server's own switches, as they were typed.</param>
        private static IEnumerable<String> DNSListensOf(IReadOnlyList<String> Rest)
        {

            var port     = DNSPortOf(Rest) ?? DNSServerSettings.DefaultDNSPort;
            var address  = "";

            for (var i = 0; i + 1 < Rest.Count; i++)
                if (Rest[i] == "--listen" && DNSServerSettings.TryParseListen(Rest[i + 1], out var listen) && listen is not IPvXAddress)
                    address = listen.IsIPv6 ? $"[{DNSServerSettings.TextOf(listen)}]:" : $"{DNSServerSettings.TextOf(listen)}:";

            if (!Rest.Contains("--no-udp"))
                yield return $"ListenDatagram={address}{port}";

            if (!Rest.Contains("--no-tcp"))
                yield return $"ListenStream={address}{port}";

        }

        #endregion


        public static async Task<Int32> Main(String[] Arguments)
        {

            Console.OutputEncoding = System.Text.Encoding.UTF8;

            #region Arguments

            // Every node's switches first. What is left is the name server's
            // own, as it was typed.
            var arguments = NodeArguments.Parse(Arguments);

            if (arguments.Refused(Usage, MorePorts: [ .. PortsOf(arguments.Rest) ], MoreListens: DNSListensOf(arguments.Rest)) is Int32 refused)
                return refused;

            IPPort?                dnsPort         = null;
            IPAddress?             listen          = null;
            var                    noUDP           = false;
            var                    noTCP           = false;
            Boolean?               serveLinkLocal  = null;
            Boolean?               forward         = null;
            TimeSpan?              forwardTimeout  = null;
            Boolean?               dot             = null;
            IPPort?                dotPort         = null;
            WebCertificateSource?  dotCert         = null;
            Boolean?               doh             = null;
            IPPort?                dohPort         = null;
            HTTPPath?              dohPath         = null;
            WebCertificateSource?  dohCert         = null;
            Boolean?               rateLimit       = null;
            Int32?                 rateLimitRPS    = null;
            Int32?                 rateLimitSlip   = null;
            Int32?                 maxTCPConns     = null;
            Boolean?               dso             = null;
            Boolean?               dnsPush         = null;
            Boolean?               dnsPushOverTCP  = null;
            Boolean?               dnsPushProxy    = null;
            String?                dnssecKeysDir   = null;

            var rest = arguments.Rest;

            for (var i = 0; i < rest.Count; i++)
            {
                switch (rest[i])
                {

                    case "--dns-port":
                        if (i + 1 < rest.Count && UInt16.TryParse(rest[i + 1], out var parsedDNSPort) && parsedDNSPort > 0)
                        {
                            dnsPort = IPPort.Parse(parsedDNSPort);
                            i++;
                        }
                        else
                        {
                            NodeProgram.Say(Console.Error, "Missing or invalid port number after --dns-port!");
                            return 2;
                        }
                        break;

                    case "--listen":
                        if (!NodeArguments.TryTakeValue(rest, ref i, out var listenText) ||
                            !DNSServerSettings.TryParseListen(listenText, out var parsedListen))
                        {
                            NodeProgram.Say(Console.Error, "Missing or invalid address after --listen: an IPv4 or IPv6 address, or \"any\"!");
                            return 2;
                        }
                        listen = parsedListen;
                        break;

                    case "--no-udp":
                        noUDP = true;
                        break;

                    case "--no-tcp":
                        noTCP = true;
                        break;

                    case "--serve-link-local":
                        serveLinkLocal = true;
                        break;

                    case "--no-serve-link-local":
                        serveLinkLocal = false;
                        break;

                    case "--forward":
                        forward = true;
                        break;

                    case "--no-forward":
                        forward = false;
                        break;

                    case "--forward-timeout":
                        if (!NodeArguments.TryTakeValue(rest, ref i, out var timeoutText) ||
                            !DNSServerSettings.TryParseTTL(timeoutText, out var parsedTimeout) ||
                            parsedTimeout <= TimeSpan.Zero ||
                            parsedTimeout > TimeSpan.FromMinutes(5))
                        {
                            NodeProgram.Say(Console.Error, "Missing or invalid duration after --forward-timeout (e.g. 5s, up to 5m)!");
                            return 2;
                        }
                        forwardTimeout = parsedTimeout;
                        break;

                    case "--dot":
                        dot = true;
                        break;

                    case "--no-dot":
                        dot = false;
                        break;

                    case "--dot-port":
                        if (i + 1 < rest.Count && UInt16.TryParse(rest[i + 1], out var parsedDoTPort) && parsedDoTPort > 0)
                        {
                            dotPort = IPPort.Parse(parsedDoTPort);
                            i++;
                        }
                        else
                        {
                            NodeProgram.Say(Console.Error, "Missing or invalid port number after --dot-port!");
                            return 2;
                        }
                        break;

                    case "--dot-cert":
                        if (!NodeArguments.TryTakeValue(rest, ref i, out var dotCertText) ||
                            !DNSServerSettings.TryParseCertificateArgument(dotCertText, out var parsedDoTCert))
                        {
                            NodeProgram.Say(Console.Error, "Missing or invalid certificate source after --dot-cert ('store' or '<fullchain.pem>[,<privkey.pem>]')!");
                            return 2;
                        }
                        dotCert = parsedDoTCert;
                        break;

                    case "--doh":
                        doh = true;
                        break;

                    case "--no-doh":
                        doh = false;
                        break;

                    case "--doh-port":
                        if (i + 1 < rest.Count && UInt16.TryParse(rest[i + 1], out var parsedDoHPort) && parsedDoHPort > 0)
                        {
                            dohPort = IPPort.Parse(parsedDoHPort);
                            i++;
                        }
                        else
                        {
                            NodeProgram.Say(Console.Error, "Missing or invalid port number after --doh-port!");
                            return 2;
                        }
                        break;

                    case "--doh-path":
                        if (!NodeArguments.TryTakeValue(rest, ref i, out var dohPathText) ||
                            !dohPathText.StartsWith('/') ||
                            dohPathText.Any(Char.IsWhiteSpace))
                        {
                            NodeProgram.Say(Console.Error, "Missing or invalid URI path after --doh-path (must begin with '/', e.g. /dns-query)!");
                            return 2;
                        }
                        dohPath = HTTPPath.Parse(dohPathText);
                        break;

                    case "--doh-cert":
                        if (!NodeArguments.TryTakeValue(rest, ref i, out var dohCertText) ||
                            !DNSServerSettings.TryParseCertificateArgument(dohCertText, out var parsedDoHCert))
                        {
                            NodeProgram.Say(Console.Error, "Missing or invalid certificate source after --doh-cert ('store' or '<fullchain.pem>[,<privkey.pem>]')!");
                            return 2;
                        }
                        dohCert = parsedDoHCert;
                        break;

                    case "--rate-limit":
                        if (!NodeArguments.TryTakeValue(rest, ref i, out var rpsText) ||
                            !Int32.TryParse(rpsText, out var parsedRPS) ||
                            parsedRPS is < 1 or > 1000000)
                        {
                            NodeProgram.Say(Console.Error, "Missing or invalid responses-per-second number (1..1000000) after --rate-limit!");
                            return 2;
                        }
                        rateLimit    = true;
                        rateLimitRPS = parsedRPS;
                        break;

                    case "--no-rate-limit":
                        rateLimit = false;
                        break;

                    case "--rate-limit-slip":
                        if (!NodeArguments.TryTakeValue(rest, ref i, out var slipText) ||
                            !Int32.TryParse(slipText, out var parsedSlip) ||
                            parsedSlip is < 0 or > 1000)
                        {
                            NodeProgram.Say(Console.Error, "Missing or invalid slip count (0..1000) after --rate-limit-slip!");
                            return 2;
                        }
                        rateLimitSlip = parsedSlip;
                        break;

                    case "--max-tcp-connections":
                        if (!NodeArguments.TryTakeValue(rest, ref i, out var maxTcpText) ||
                            !Int32.TryParse(maxTcpText, out var parsedMaxTCP) ||
                            parsedMaxTCP is < 0 or > 65535)
                        {
                            NodeProgram.Say(Console.Error, "Missing or invalid connection count (0..65535) after --max-tcp-connections!");
                            return 2;
                        }
                        maxTCPConns = parsedMaxTCP;
                        break;

                    case "--dso":
                        dso = true;
                        break;

                    case "--no-dso":
                        dso = false;
                        break;

                    case "--dns-push":
                        dnsPush = true;
                        break;

                    case "--no-dns-push":
                        dnsPush = false;
                        break;

                    case "--dns-push-over-tcp":
                        dnsPushOverTCP = true;
                        break;

                    case "--dns-push-proxy":
                        dnsPushProxy = true;
                        break;

                    case "--no-dns-push-proxy":
                        dnsPushProxy = false;
                        break;

                    case "--dnssec-keys":
                        if (!NodeArguments.TryTakeValue(rest, ref i, out var dnssecDirText) || String.IsNullOrWhiteSpace(dnssecDirText))
                        {
                            NodeProgram.Say(Console.Error, "Missing directory path after --dnssec-keys!");
                            return 2;
                        }
                        dnssecKeysDir = dnssecDirText.Trim();
                        break;

                    default:
                        return NodeArguments.Unknown(rest[i], Usage);

                }
            }

            if (noUDP && noTCP && dot != true && doh != true)
            {
                NodeProgram.Say(Console.Error, "--no-udp and --no-tcp together without --dot or --doh leave DNS answered nowhere!");
                return 2;
            }

            var root = NodeProgram.RepositoryRoot("DNSServerCLI.slnx");

            #endregion

            #region The DNS server

            DNSServerNode node;

            try
            {
                node = new DNSServerNode(
                           HTTPHostname:      arguments.HTTPHostname,
                           HTTPPort:          arguments.Port,
                           AccountsPath:      arguments.AccountsPathBelow(root),
                           ConfigFile:        new WWCPConfigFile(arguments.ConfigFilePathBelow(root)),
                           Frontend:          arguments.Frontend,
                           CertificatesPath:  arguments.CertificatesPath,
                           ConsoleLogLevel:   arguments.ConsoleLogLevel,
                           LogPath:           arguments.LogPathBelow(root),
                           BridgeDebugLog:    !arguments.NoTrace,
                           SSH:               arguments.SSH,
                           Web:               arguments.Web,

                           // The switches of this start, over the "dnsServer"
                           // section: for this start only, never written back.
                           CommandLine:       settings => settings with {
                                                  Port            = dnsPort        ?? settings.Port,
                                                  Listen          = listen         ?? settings.Listen,
                                                  UDP             = !noUDP && settings.UDP,
                                                  TCP             = !noTCP && settings.TCP,
                                                  ServeLinkLocal  = serveLinkLocal ?? settings.ServeLinkLocal,
                                                  Forward         = settings.Forward with {
                                                                        Enabled = forward        ?? settings.Forward.Enabled,
                                                                        Timeout = forwardTimeout ?? settings.Forward.Timeout
                                                                    },
                                                  DoT             = settings.DoT with {
                                                                        Enabled     = dot     ?? settings.DoT.Enabled,
                                                                        Port        = dotPort ?? settings.DoT.Port,
                                                                        Certificate = dotCert ?? settings.DoT.Certificate
                                                                    },
                                                  DoH             = settings.DoH with {
                                                                        Enabled     = doh     ?? settings.DoH.Enabled,
                                                                        Port        = dohPort ?? settings.DoH.Port,
                                                                        Path        = dohPath ?? settings.DoH.Path,
                                                                        Certificate = dohCert ?? settings.DoH.Certificate
                                                                    },
                                                  RateLimit       = settings.RateLimit with {
                                                                        Enabled            = rateLimit     ?? settings.RateLimit.Enabled,
                                                                        ResponsesPerSecond = rateLimitRPS  ?? settings.RateLimit.ResponsesPerSecond,
                                                                        Slip               = rateLimitSlip ?? settings.RateLimit.Slip,
                                                                        MaxTCPConnections  = maxTCPConns   ?? settings.RateLimit.MaxTCPConnections
                                                                    },
                                                  DSO                 = settings.DSO with {
                                                                            Enabled     = dso            ?? settings.DSO.Enabled,
                                                                            Push        = dnsPush        ?? settings.DSO.Push,
                                                                            PushOverTCP = dnsPushOverTCP ?? settings.DSO.PushOverTCP,
                                                                            PushProxy   = dnsPushProxy   ?? settings.DSO.PushProxy
                                                                        },
                                                  DNSSECKeysDirectory = dnssecKeysDir ?? settings.DNSSECKeysDirectory
                                              }

                           // What systemd handed over for the port of DNS -
                           // dnsservercli.socket, as --systemd-socket writes
                           // it - the node takes by itself: SystemdSockets.Current.
                       );
            }
            catch (Exception e)
            {
                return NodeProgram.CouldNotBeSetUp(DNSServerNode.DNSServerKind, e, arguments.Verbose);
            }

            await using (node)
            {

                if (node.ImportCertificates(arguments, out _) is Int32 notImported)
                    return notImported;

                if (arguments.ListCertificates)
                    node.ListCertificates();

                if (await node.Started(arguments.Verbose, WhatToDoAbout, SwitchOf: SwitchOf) is Int32 notStarted)
                    return notStarted;

                #region What somebody who just started this needs to know

                foreach (var line in node.Banner(BesideTheInterfaces:  BesideTheWebInterface(node),
                                                 OfTheKind:            OfTheKind(node)))
                    Console.WriteLine(line);

                #endregion

                #region The command line, until 'quit', Ctrl+C or SIGTERM

                // The node's: a prompt where somebody can type, and waiting
                // where nobody can, with the log sharing the screen.
                await new DNSServerCLI(node).RunUntilStopped();

                #endregion

            }

            #endregion

            return 0;

        }

    }

}
