# DNSServerCLI

![The EV charging test environment, the DNS server (DNS) highlighted](docs/EVChargingTestEnvironment.svg)

[![CI](https://github.com/OpenChargingCloud/DNSServerCLI/actions/workflows/ci.yml/badge.svg)](https://github.com/OpenChargingCloud/DNSServerCLI/actions/workflows/ci.yml)
[![Nightly](https://github.com/OpenChargingCloud/DNSServerCLI/actions/workflows/nightly.yml/badge.svg)](https://github.com/OpenChargingCloud/DNSServerCLI/actions/workflows/nightly.yml)

One name server for a local network: authoritative DNS over UDP, TCP, TLS
(DoT, RFC 7858), HTTPS (DoH over HTTP/2 and HTTP/1.1, RFC 8484) and SSH - with
optional split-horizon upstream forwarding - managed from a web interface, a
JSON API and a prompt at the console and over SSH, until 'quit' or Ctrl+C.

It answers with the records it is given: in its web interface, at its prompt
(`aRecords add www.lan 192.168.1.10`, `mxRecords add lan 10 mail.lan`,
`httpsRecords add lan 1 . alpn="h2,h3"`, `ptrRecords add 192.168.1.10 www.lan`),
over SSH, or in the `dnsServer` section of its configuration file - and for
the zones it is given (`zones add lan`) authoritatively, with the SOA and NS
records it makes for them. With upstream forwarding switched on (`--forward`),
names outside its own zones and records are asked of the node's own DNS client.
Whatever is added or removed is in effect at once and written back to that
file, so that the next start answers the same.

It is a sibling of [NTSServerCLI](https://github.com/OpenChargingCloud/NTSServerCLI),
[PKICLI](https://github.com/OpenChargingCloud/PKICLI) and the others, and is
built the same way. The DNS server itself - the wire format, the listeners,
the authoritative lookups - is [Hermod](https://github.com/Vanaheimr/Hermod)'s;
what every program of the family has - the sign-in, the name servers it asks
itself, the groups of time servers and the certificates they are held to, the
SSH server with its command line, and the log - is
[WWCP_Node](https://github.com/OpenChargingCloud/WWCP_Node); what is the DNS
server's own is in [DNSServer](https://github.com/OpenChargingCloud/DNSServer).


### Getting it

The libraries it is built from are submodules, so they have to come along:

```
git clone --recurse-submodules https://github.com/OpenChargingCloud/DNSServerCLI.git
```

If you already cloned it without them:

```
git submodule update --init --recursive
```

**On Windows**, turn long paths on first: `git config --global core.longpaths true`.


### Building and running it

.NET 11 and Node 22 or newer. The build runs `npm ci` and `npm run build` for
the web interface itself whenever its inputs changed, and embeds it into the
assembly; `-p:SkipFrontendBuild=true` builds the rest alone.

```
dotnet build DNSServerCLI.slnx
dotnet run --project DNSServerCLI
```

(The compiled executable is `cloud.charging.open.DNSServer` below
`DNSServerCLI/bin/...`.) `./run.sh` takes the same switches; `--help` lists all
of them.
Without a configuration file it answers DNS on port 53, UDP and TCP, on every
address of both families, with no record at all - and serves its web
interface, its JSON API, its command line over SSH and DNS over SSH on
127.0.0.1 only: http://127.0.0.1:2362/ and port 22362 (`--any` for every
address). At the first start it makes one account, `root`, and shows its
password once, on the console.

Two things may stand in the way of port 53:

* **On Linux**, a port below 1024 takes `CAP_NET_BIND_SERVICE`:
  `sudo setcap cap_net_bind_service=+ep $(readlink -f $(which dotnet))` - or
  systemd binds it, see [docs/systemd.md](docs/systemd.md) -
  and systemd-resolved may hold 127.0.0.53:53 already.
* **On Windows**, the DNS Server role or Internet Connection Sharing hold 53.

A start that cannot have its port ends there and says which switch to give
instead. Every switch of the name server says for one start what the
`dnsServer` section says for every start:

| switch | |
|---|---|
| `--dns-port <n>` | the UDP and TCP port of DNS (53) |
| `--listen <address>` | where DNS listens (`any` for both families, `0.0.0.0` IPv4 only, `::` IPv6 only, or a single IP) |
| `--no-udp` | no DNS over UDP |
| `--no-tcp` | no DNS over TCP |
| `--serve-link-local` | answer unicast queries for `.local` and link-local reverse names from local zones/records instead of NXDOMAIN (RFC 6762 §22.1) |
| `--forward` / `--no-forward` | forward names outside local zones and records to the node's upstream DNS client (split-horizon DNS, RFC 8499 §6) |
| `--forward-timeout <d>` | upstream forwarding query timeout (e.g. `5s`) |
| `--dot` / `--no-dot` | answer DNS over TLS (DoT, RFC 7858) |
| `--dot-port <n>` | the TCP port of DoT (853) |
| `--dot-cert <source>` | `store` (TLS server identity for `'dot'`) or `<fullchain.pem>[,<privkey.pem>]` |
| `--doh` / `--no-doh` | answer DNS over HTTPS (DoH, RFC 8484; HTTP/2 + HTTP/1.1 via ALPN) |
| `--doh-port <n>` | the TCP port of DoH (443) |
| `--doh-path <path>` | the URI path of DoH (`/dns-query`) |
| `--doh-cert <source>` | `store` (TLS server identity for `'doh'`) or `<fullchain.pem>[,<privkey.pem>]` |
| `--rate-limit <rps>` / `--no-rate-limit` | per-prefix UDP Response Rate Limiting (RRL) in responses per second |
| `--rate-limit-slip <n>` | send a truncated (`TC=1`) slip reply on every N-th throttled UDP query (`0` drops silently) |
| `--max-tcp-connections <n>` | cap concurrent incoming TCP and DoT stream connections (`0` unbounded) |
| `--dso` / `--no-dso` | enable or disable DNS Stateful Operations (RFC 8490; enabled by default) |
| `--dns-push` / `--no-dns-push` | enable or disable DNS Push Notifications (RFC 8765; enabled by default) |
| `--dns-push-over-tcp` | also allow DNS Push over plain TCP (RFC 8765 § 5 local/test override) |
| `--dns-push-proxy` / `--no-dns-push-proxy` | proxy DNS Push subscriptions for external names via the node's upstream DNS client |
| `--dnssec-keys <dir>` | directory where authoritative DNSSEC private signing keys are stored (default: `dnssec/` beside `configuration.json`) |

For a first try without privileges:

```
dotnet run --project DNSServerCLI -- --dns-port 5353 --listen 127.0.0.1
```

and, at its prompt, `aRecords add www.example.org 192.0.2.10` - or on the
Records page of http://127.0.0.1:2362/; then, from another terminal,
`dig @127.0.0.1 -p 5353 www.example.org`.


### Running it as a service

On Linux it runs under systemd. `cloud.charging.open.DNSServer --systemd-unit` writes the
service unit. `--systemd-socket` writes the socket unit, which binds port 53
for it, over UDP and TCP, if you want that. The server tells systemd when it is ready,
pings the watchdog, and writes the journal with a priority on each line.
What it keeps goes to `/var/lib/dnsservercli`. The password of the first
start goes to a file instead of the journal. Installing, updating and
removing it, step by step: **[docs/systemd.md](docs/systemd.md)**.


### The configuration

`configuration.json` below the repository root, or what `--config` names. The
section of the name server, with every key and its default:

```json
{
  "dnsServer": {
    "listen":          "any",
    "port":            53,
    "udp":             true,
    "tcp":             true,
    "defaultTTL":      3600,
    "serveLinkLocal":  false,
    "forward":         { "enabled": false },
    "dot":             { "enabled": false, "port": 853, "certificate": "store" },
    "doh":             { "enabled": false, "port": 443, "path": "/dns-query", "http2": true, "certificate": "store" },
    "rateLimit":       { "enabled": false, "responsesPerSecond": 20, "windowSeconds": 5, "slip": 2, "ipv4PrefixLength": 24, "ipv6PrefixLength": 56, "maxTCPConnections": 256 },
    "dso":             { "enabled": true, "inactivityTimeout": 15, "keepaliveInterval": 3600, "push": true, "pushOverTCP": false, "pushProxy": false, "maxSubscriptionsPerClient": 100, "maxQueuedChanges": 10000 },
    "records":     [
                     "www.example.org.         600     IN   A          192.0.2.10",
                     "www.example.org.         600     IN   AAAA       2001:db8::10",
                     "example.org.             3600    IN   TXT        \"v=spf1 -all\"",
                     "docs.example.org.        3600    IN   CNAME      www.example.org.",
                     "example.org.             3600    IN   MX         10 mail.example.org.",
                     "_ocpp._tcp.example.org.  3600    IN   SRV        0 5 443 csms.example.org.",
                     "10.2.0.192.in-addr.arpa. 3600    IN   PTR        www.example.org.",
                     "example.org.             3600    IN   CAA        0 issue \"letsencrypt.org\"",
                     "_443._tcp.example.org.   3600    IN   TLSA       3 1 1 0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
                     "host.example.org.        3600    IN   SSHFP      4 2 0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
                     "example.org.             3600    IN   HTTPS      1 . alpn=\"h2,h3\""
                   ],
    "zones":       [ {
                     "name":         "example.org.",
                     "nameServers":  [ "ns.example.org." ],
                     "hostmaster":   "hostmaster@example.org",
                     "serial":       2026112500,
                     "refresh":      86400,
                     "retry":        7200,
                     "expire":       1209600,
                     "minimum":      3600,
                     "transfer":     [ "192.0.2.53", "2001:db8:53::/48" ],
                     "transferKeys": [ "ns2-transfer." ],
                     "notify":       [ "192.0.2.53" ]
                   }, {
                     "name":         "mirror.example.org.",
                     "primaries":    [ "192.0.2.1:53" ],
                     "primaryKey":   "ns2-transfer."
                   } ],
    "ssh":         {
                     "enabled":  true,
                     "clients":  [ { "name": "cs001", "keys": [ "ssh-ed25519 AAAA... cs001" ], "enabled": true } ]
                   },
    "tsigKeys":    [ { "name": "ns2-transfer.", "algorithm": "hmac-sha256", "secret": "base64..." } ]
  }
}
```

The records are zone-file lines (RFC 1035 § 5.1), each with its name complete,
as the prompt writes them. That is the one form every type of record has: a
record the prompt does not have its own command for - such as a NAPTR or DNSKEY -
can be written into the file by hand, and is answered from the next start on. A
line that cannot be read, or an unknown key in `"dnsServer"`, stops the start
with what is wrong in it.

`"dot"` and `"doh"` serve DNS over TLS (RFC 7858, port 853) and DNS over HTTPS
(RFC 8484, port 443 and `/dns-query`, speaking HTTP/2 and HTTP/1.1 via ALPN).
Their `"certificate"` is either `"store"` - choosing a `tlsServerIdentity` or
server key assigned to listener `dot` or `doh` in the node's certificate store -
or `{ "fullchain": "cert.pem", "privateKey": "key.pem" }`.

`"forward"` enables split-horizon DNS (RFC 8499 § 6): local zones and
standalone records are answered authoritatively first, and every other name is
forwarded to the node's own `dnsClient` (configured in the `"dnsClient"`
section or on the DNS client page). `"serveLinkLocal"` overrides RFC 6762
§ 22.1's default unicast `NXDOMAIN` for `.local` and link-local reverse names
when a local test network resolves `.local` over unicast DNS. `"rateLimit"`
enables per-prefix UDP Response Rate Limiting (RRL, `/24` IPv4 and `/56` IPv6
by default, answering every `"slip"`-th throttled UDP packet with `TC=1` so
legitimate resolvers retry over TCP) and caps concurrent incoming TCP and DoT
stream connections (`"maxTCPConnections"`). `"dso"` configures DNS Stateful
Operations (RFC 8490) and DNS Push Notifications (RFC 8765): clients connected
over DoT or DNS-over-SSH (or plain TCP when `"pushOverTCP"` is on) can
establish DSO sessions and `SUBSCRIBE` to local primary or secondary zone
records, receiving immediate `PUSH` updates whenever records change or a
secondary transfers a new serial; with `"pushProxy"` enabled, subscriptions for
names outside local zones are also watched upstream via a shared
`DNSPushProxy`.

The zones are those the name server is authoritative for: a name and every
name below it. Primary zones make their SOA and NS records themselves; only
`"name"` is needed: the name servers are `ns.` and the zone, the hostmaster
`hostmaster@` and the zone (RFC 2142 § 7), the timers those of RFC 1912 § 2.2,
with an hour as the negative TTL (RFC 2308 § 5). The serial is YYYYMMDDnn and
is counted on by every change of a record or SOA parameter in the zone. The
name servers, hostmaster and timers of a primary zone can be changed at runtime
from the prompt, the JSON API or the web interface, bumping the serial and
notifying secondaries at once. An SOA, NS or CNAME record at the name of a
primary zone stops the start.

A zone with `"primaries"` is a **secondary zone**: it pulls its SOA and records
over TCP from one or more primary servers (SOA serial check followed by single-
or multi-message AXFR, optionally signed and verified with `"primaryKey"` from
`"tsigKeys"`), schedules refreshes and retries from the transferred SOA timers,
wakes immediately on an incoming `NOTIFY` (RFC 1996, Opcode 4) from a configured
primary, persists its transferred snapshot across restarts, refuses local
record edits inside the zone, and answers `SERVFAIL` (`AA=0`) before its initial
transfer or once its SOA `expire` timer elapses while primaries remain
unreachable (RFC 1034 § 4.3.5).

A zone may also serve secondaries of its own: other name servers that ask for
the whole of it - AXFR (RFC 5936), or IXFR (RFC 1995), which this server
answers with the SOA alone where the secondary is up to date and with the
whole zone otherwise - over TCP. `"transfer"` are their addresses and prefixes,
`"transferKeys"` the TSIG keys (RFC 8945) a request may be signed with instead,
from whatever address; a zone without either is transferred to nobody, and a
request from anybody else is REFUSED. A transfer carries the zone's SOA, its
records, the NS records and the glue of a zone within it, and its SOA again -
split automatically across multiple 64 KiB DNS messages when a large zone does
not fit into one (RFC 5936 § 2.2), with chained TSIG MACs and TSIG Timers on
continuation messages (RFC 8945 § 5.3.1). `"notify"`
are the secondaries told of each new serial (NOTIFY, RFC 1996) - and of every
serial at the start - so that they ask now rather than at their next refresh;
an address, with a port where not 53. `"tsigKeys"` are written by hand, with
`tsig-keygen ns2-transfer` making one: their secrets are in this file and never
in an answer of the JSON API, and they are known from the next start on.

`"ssh"` is DNS over SSH: the subsystem `dns@open.charging.cloud` of the node's
SSH server, which carries DNS as over TCP - a two-octet length before every
message - and is answered with the same records and zones. A charging station
that runs OCPP over SSH resolves its names over the connection it has anyway,
against the host key it pins for OCPP. It is on unless `"enabled"` says
otherwise, and is asked by the DNS clients listed here - each under its name,
with one of its keys as an `authorized_keys` line (`from="..."` and
`expiry-time="..."` hold, and with `cert-authority` it is the key of an SSH CA
whose user certificates let the client in) - and by every account allowed to
run `dnsquery`. A DNS client gets nothing but the subsystem: no command line,
no SFTP. OpenSSH asks with `ssh -s -p 22362 cs001@127.0.0.1 dns@open.charging.cloud`;
the SSH server listens where the web interface does, so `--any` offers it in
the network.


### The prompt

Beside every node's commands - `queryDNS` among them, which asks the name
servers this node uses itself - the DNS server has:

* `dnsServer` - where it listens (UDP, TCP, DoT, DoH and SSH), forwarding and
  link-local state, how many records of which type it answers with, the zones
  it is authoritative for, and how much it answered - plus runtime switches:
  `dnsServer forward on|off [<timeout>|default]`,
  `dnsServer linkLocal on|off`,
  `dnsServer dot on|off [<port>] [store|<cert>[,<key>]]`,
  `dnsServer doh on|off [<port>] [<path>] [store|<cert>[,<key>]]`,
  `dnsServer rateLimit [on|off] [rps=<n>] [slip=<n>] [window=<d>] [maxTcp=<n>]`,
  `dnsServer dso [on|off] [push=on|off] [tcp=on|off] [proxy=on|off] [inactivity=<d>] [keepalive=<d>] [maxSubs=<n>]` (without arguments lists active DSO sessions, live push subscriptions and upstream proxy watches), and
  `dnsServer metrics` (detailed breakdown by transport, query type, response code, answering mode, rate limiting and DSO/Push);
* `records [<name>]` - every record, or those of one name, as zone-file lines;
* `aRecords`, `aaaaRecords`, `txtRecords`, `cnameRecords`, `mxRecords`,
  `srvRecords`, `ptrRecords`, `caaRecords`, `tlsaRecords`, `sshfpRecords`,
  `svcbRecords`, `httpsRecords` - the records of one type, each the same way:

  | | |
  |---|---|
  | `aRecords [<name>]` | the A records, or those of one name |
  | `aRecords add <name> <IPv4> [<ttl>]` | the name answers with the address as well |
  | `aRecords remove <name> [<IPv4>]` | the name no longer answers with the address, or with any where none is given (`delete` works as well) |
  | `aaaaRecords add <name> <IPv6> [<ttl>]` | the same for an IPv6 address; `2001:db8::10` and `2001:0db8:0:0:0:0:0:10` are one address |
  | `txtRecords add <name> "<text>" [<ttl>]` | the name answers with the text as well: SPF, DMARC, the proof of who holds a domain. A text with spaces is put in double quotes, and within them `\"` is a double quote and `\\` a backslash, as in a zone file (`txtRecords add example.org "say \"hello\""`); one longer than 255 octets is answered in pieces, which a reader puts together again (RFC 7208 § 3.3) |
  | `cnameRecords add <name> <target> [<ttl>]` | the name is an alias of the target |
  | `mxRecords add <name> <preference> <exchange> [<ttl>]` | the mail of the name is taken by the exchange as well, the lowest preference first (RFC 5321 § 5.1). `mxRecords remove <name> [<preference> <exchange> \| <exchange>]` |
  | `srvRecords add <name> <priority> <weight> <port> <target> [<ttl>]` | the service - `_ocpp._tcp.example.org` - is at the target and port as well (RFC 2782). `srvRecords remove <name> [<priority> <weight> <port> <target> \| <target>]` |
  | `ptrRecords add <address\|name> <target> [<ttl>]` | the address points to the name (`192.0.2.10` becomes `10.2.0.192.in-addr.arpa.`). `ptrRecords remove <address\|name> [<target>]` |
  | `caaRecords add <name> <flags> <tag> "<value>" [<ttl>]` | Certification Authority Authorization policy (RFC 8659), e.g. `caaRecords add example.org 0 issue "letsencrypt.org"` |
  | `tlsaRecords add <name> <usage> <selector> <matchingType> <hex> [<ttl>]` | DANE TLS certificate or SPKI association (RFC 6698), accepting numbers or mnemonics (`dane-ee`, `spki`, `sha256`) |
  | `sshfpRecords add <name> <algorithm> <fingerprintType> <hex> [<ttl>]` | SSH host public-key fingerprint (RFC 4255, RFC 7479, RFC 8709), accepting numbers or mnemonics (`ed25519`, `sha256`) |
  | `svcbRecords add <name> <priority> <target> [<param> ...] [<ttl>]` | general service binding with RFC 9460 SvcParams (e.g. `alpn=dot port=853`) |
  | `httpsRecords add <name> <priority> <target> [<param> ...] [<ttl>]` | HTTPS service binding with RFC 9460 SvcParams (e.g. `1 . alpn="h2,h3" port=8443`) |

  The TTL is a number of seconds, or one with `s`, `m`, `h` or `d` after it
  (`10m`, `1h`); without one, `defaultTTL`. The records of one name and type
  share their TTL (RFC 2181 § 5.2), so a TTL given now is the others' of the
  name and type as well, and the answer says so.
* `zones` - the zones the name server is authoritative for, with the SOA and
  NS records it makes for them:

  | | |
  |---|---|
  | `zones [<zone>]` | every zone, or one, with its serial, hostmaster, SOA and NS records |
  | `zones add <zone> [<nameServer> ...]` | the name server is primary for the zone from now on; without name servers, `ns.` and the zone. A name server in the zone without an A or AAAA record is said, since a resolver cannot find it |
  | `zones addSecondary <zone> <primary[:port]> ... [key=<tsigKey>]` | add a secondary zone pulled over TCP (AXFR) from one or more primaries, optionally authenticated with a TSIG key |
  | `zones remove <zone>` | it no longer is; a primary zone's SOA and NS records go while its standalone records stay, a secondary zone's transferred snapshot goes with it (`delete` works as well) |
  | `zones soa <zone> [hostmaster=<mail>] [refresh=<d>] [retry=<d>] [expire=<d>] [minimum=<d>] [ns=<ns1,ns2>]` | update SOA parameters and/or NS records of a primary zone at runtime, bumping its serial |
  | `zones nameServers <zone> <ns1> [<ns2> ...]` | replace the authoritative NS records (and SOA MNAME) of a primary zone at runtime |
  | `zones primaries <zone> <primary[:port]> ... [key=<tsigKey>\|none]` | update the primary servers and TSIG key of a secondary zone and trigger a refresh |
  | `zones refresh <zone>` | check the primary SOA serial and pull an updated AXFR immediately |
  | `zones transfer <zone> <address\|prefix> ... \| none` | the zone may be transferred to these secondaries from now on, and to nobody else - but by a key |
  | `zones transferKeys <zone> <key> ... \| none` | to a request signed with one of these TSIG keys of `"tsigKeys"` as well |
  | `zones notify <zone> <address[:port]> ... \| none` | these secondaries are told of each new serial |
| `zones dnssec <zone>` | show online DNSSEC signing status, signature expiry, active keys and copy-pasteable DS records (SHA-256 & SHA-384) |
| `zones dnssec <zone> on [alg=<alg>] [denial=nsec\|nsec3] [salt=<hex\|none>] [iterations=<n>] [optout=on\|off] [validity=<d>] [resign=<d>] [csk=on\|off]` | enable online DNSSEC signing on a primary zone (ECDSAP256SHA256 / ECDSAP384SHA384 / ED25519 / ED448 / RSASHA256 / RSASHA512, NSEC or NSEC3) |
| `zones dnssec <zone> off` | disable online DNSSEC signing on a primary zone |
| `zones dnssec resign <zone>` | force immediate re-signing with fresh RRSIG validity and bumped SOA serial |
| `zones dnssec rollover <zone> [zsk\|ksk\|all]` | rotate ZSK, KSK, or all active signing keys and re-sign immediately |

  `zones` lists with every zone whom it is transferred to, its last transfer -
  or the last refused, and why - and whether each secondary answered its last
  NOTIFY.

  A question for a name in a zone is answered from the zone: a name that is
  not there is NXDOMAIN, and a name without the type asked NODATA, both with
  the zone's SOA, so that a resolver may keep the "no" (RFC 2308). A name above
  a zone is REFUSED - not NXDOMAIN, which would deny the zone with it (RFC
  8020). The records in no zone are answered by their name, as before. Zones
  may be within each other: a name is in the one with the longest name.
* `dnsClients` - the machines that may ask over SSH:

  | | |
  |---|---|
  | `dnsClients` | every DNS client, with its keys and what it asked last - and the accounts that asked |
  | `dnsClients add <name> <authorized_keys line>` | let a client in with a key: a new client, or one more key of one |
  | `dnsClients remove <name> [<fingerprint>]` | take a client out, or one of its keys (`delete` works as well) |
  | `dnsClients enable\|disable <name>` | switch a client on or off |
  | `dnsClients ssh on\|off` | answer DNS over SSH, or not |

  A client taken out, switched off or left without the key it came with has
  its session ended at once.

A name is complete, with or without its trailing dot, and compared without
regard to case. A name with a CNAME has no other record, and one CNAME only
(RFC 1034 § 3.6.2): a CNAME is refused where the name has records - the name
of a zone among them, with its SOA and NS records - and a record where the
name has a CNAME. Every change is logged with whoever made it.

The prompt is the console's, and every account's over SSH:
`ssh -p 22362 root@127.0.0.1`. The commands are the DNS server's and not this
program's: they live in `libs/DNSServer/DNSServer/CommandLine/`, the node hands
them to whoever signs in over SSH by itself, and `libs/DNSServer` tests them -
so that a DNS server run by another program can be told the same.


### The web interface

http://127.0.0.1:2362/, signed in with an account of the node. Beside what
every node shows - its configuration, the name and time servers it asks
itself, the SSH server, the certificate store and the log - the DNS server
has four pages of its own:

* **Name server** - whether it answers, where (UDP, TCP, DoT, DoH and SSH),
  split-horizon upstream forwarding and link-local settings, per-prefix UDP
  Response Rate Limiting and TCP/DoT stream limits, the `dig` line to ask it
  with, its records by type, its zones, the default TTL, and detailed metrics
  by transport, query type, response code, answering mode and rate limiting;
* **Records** - every record, of every type, as the name server answers with
  it; an A, AAAA, TXT, CNAME, MX, SRV, PTR, CAA, TLSA, SSHFP, SVCB or HTTPS
  record added with a form and removed with a button beside it. Every change is
  in effect at once and written to the configuration file;
* **Zones** - every primary and secondary zone, with its role, serial,
  hostmaster, name servers, SOA timers and records, primary servers and
  synchronization status (with an on-demand **Refresh now** button for
  secondaries), whom it is transferred to and tells of a new serial, its last
  transfer (including multi-message transfer counts) and whether its
  secondaries answered its last NOTIFY; forms to add primary or secondary
  zones, edit primary SOA parameters and NS records at runtime, update
  secondary primary servers, and configure downstream secondaries;
* **DNS clients** - whether DNS is answered over SSH, where and under which
  host key; every DNS client with the fingerprints of its keys and what it
  asked last, from where and how often, and the accounts that asked; a client
  added with its first key, another key added, a client switched off or
  removed, and DNS over SSH switched off and on.

Whoever may only look sees the same and changes nothing. The frontend is
TypeScript and SCSS, drawn with lit-html and bundled by webpack, in
`libs/DNSServer/DNSServer/Frontend`; what every kind of node shares comes from
`libs/WWCP_Node/Frontend`.


### The JSON API

Below http://127.0.0.1:2362/api/, beside every node's routes, for an account
signed in at `/ext/login` - the web interface is drawn from nothing else:

| | |
|---|---|
| `GET  v1/dnsServer` | how the name server stands: where it listens, DoT, DoH, upstream forwarding, its records by type, its zones, DNS over SSH, how much it answered |
| `GET  v1/dnsServer/settings` | the `dnsServer` section as it is in effect (with configured `tsigKeys` names and algorithms) |
| `PUT  v1/dnsServer/forward` | `{ "enabled"?, "timeout"?, "serveLinkLocal"? }` - split-horizon upstream forwarding and unicast `.local` serving |
| `PUT  v1/dnsServer/tls` | `{ "dot"?: { "enabled"?, "port"?, "certificate"? }, "doh"?: { "enabled"?, "port"?, "path"?, "http2"?, "http1Port"?, "certificate"? } }` - DNS over TLS and DNS over HTTPS |
| `PUT  v1/dnsServer/rateLimit` | `{ "enabled"?, "responsesPerSecond"?, "windowSeconds"?, "slip"?, "ipv4PrefixLength"?, "ipv6PrefixLength"?, "maxTCPConnections"? }` - UDP Response Rate Limiting and TCP/DoT stream concurrency |
| `PUT  v1/dnsServer/dso` | `{ "enabled"?, "inactivityTimeout"?, "keepaliveInterval"?, "push"?, "pushOverTCP"?, "pushProxy"?, "maxSubscriptionsPerClient"?, "maxQueuedChanges"? }` - DNS Stateful Operations (RFC 8490) and DNS Push Notifications (RFC 8765) |
| `PUT  v1/dnsServer/zones/dnssec` | `{ "name", "enabled"?, "algorithm"?, "denial"?, "nsec3Iterations"?, "nsec3Salt"?, "nsec3OptOut"?, "signatureValidity"?, "resignBefore"?, "singleKey"? }` - online DNSSEC signing policy for a primary zone |
| `POST v1/dnsServer/zones/dnssec/resign` | `{ "name" }` - force immediate re-sign of a DNSSEC-enabled primary zone |
| `POST v1/dnsServer/zones/dnssec/rollover` | `{ "name", "role"?: "zsk" \| "ksk" \| "all" }` - rotate DNSSEC signing key(s) and re-sign immediately |
| `GET  v1/dnsServer/records` | every record: name, type, class, TTL, data as a zone file writes it, the value it is removed by, and its zone-file line |
| `ADD    v1/dnsServer/records/{type}` | one record more (`a`, `aaaa`, `txt`, `cname`, `mx`, `srv`, `ptr`, `caa`, `tlsa`, `sshfp`, `svcb` or `https`) |
| `REMOVE v1/dnsServer/records/{type}` | one exact record (by `"data"` or full fields), matching records by value, or every one of the name and type |
| `GET    v1/dnsServer/zones` | every primary and secondary zone: role, name, name servers, hostmaster, serial, timers, primaries, sync status, records and notes |
| `ADD    v1/dnsServer/zones` | `{ "name", "nameServers"? }` for a primary zone, or `{ "name", "primaries": [...], "primaryKey"? }` for a secondary zone |
| `REMOVE v1/dnsServer/zones` | `{ "name" }` - one zone less |
| `PUT    v1/dnsServer/zones/soa` | `{ "name", "nameServers"?, "hostmaster"?, "refresh"?, "retry"?, "expire"?, "minimum"? }` - runtime SOA and NS update for a primary zone |
| `PUT    v1/dnsServer/zones/primaries` | `{ "name", "primaries", "primaryKey"? }` - update primary servers and TSIG key of a secondary zone |
| `POST   v1/dnsServer/zones/refresh` | `{ "name" }` - trigger an immediate SOA check / AXFR pull on a secondary zone |
| `PUT    v1/dnsServer/zones/transfer` | `{ "name", "transfer"?, "transferKeys"?, "notify"? }` - the secondaries of a zone: each list given is the whole of it, each left out stays |
| `GET    v1/dnsServer/ssh` | DNS over SSH: whether it is on and answered, where, the host key, every DNS client with its keys and what it asked, and the accounts that asked |
| `PUT    v1/dnsServer/ssh` | `{ "enabled"?, "clients"?: [ { "name", "keys", "enabled" } ] }` - DNS over SSH, and who may ask there, as a whole list |

`{type}` is `a`, `aaaa`, `txt`, `cname`, `mx`, `srv`, `ptr`, `caa`, `tlsa`,
`sshfp`, `svcb` or `https`. A record is added with the method `ADD` and taken
away with `REMOVE`, at the same path - not with a POST, which changes nothing
there. A and AAAA records carry an `"address"`, TXT records a `"text"` - taken
as it is, quotes and spaces included - a CNAME the `"target"` it is an alias
of, an MX record its `"preference"` and `"exchange"`, an SRV record its
`"priority"`, `"weight"`, `"port"` and `"target"`, a PTR record the `"target"`
it points to (its `"name"` an address as well), a CAA record `"flags"`, `"tag"`
and `"value"`, a TLSA record `"usage"`, `"selector"`, `"matchingType"` and
`"certificateAssociationData"`, an SSHFP record `"algorithm"`,
`"fingerprintType"` and `"fingerprint"`, and an SVCB or HTTPS record
`"priority"`, `"target"` and `"params"`. Multi-valued records can be removed
individually by their exact `"data"` or full fields, by their target/exchange,
or all at once by `"name"` alone:

```
curl -X ADD    -b cookies -H "Content-Type: application/json" -d '{ "name": "www.lan", "address": "192.168.1.10" }' http://127.0.0.1:2362/api/v1/dnsServer/records/a
curl -X REMOVE -b cookies -H "Content-Type: application/json" -d '{ "name": "www.lan" }'                            http://127.0.0.1:2362/api/v1/dnsServer/records/a
curl -X ADD    -b cookies -H "Content-Type: application/json" -d '{ "name": "_ocpp._tcp.lan", "priority": 0, "weight": 5, "port": 443, "target": "csms.lan" }' http://127.0.0.1:2362/api/v1/dnsServer/records/srv
curl -X ADD    -b cookies -H "Content-Type: application/json" -d '{ "name": "lan", "nameServers": [ "ns.lan" ] }'   http://127.0.0.1:2362/api/v1/dnsServer/zones
curl -X PUT    -b cookies -H "Content-Type: application/json" -d '{ "clients": [ { "name": "cs001", "keys": [ "ssh-ed25519 AAAA... cs001" ] } ] }' http://127.0.0.1:2362/api/v1/dnsServer/ssh
```

A change of the records or zones answers with what it said and the records -
or the zones - as they are now; what cannot be added is a 400, nothing to take
away a 404. A PUT of DNS over SSH answers as its GET; what it leaves out stays
as it is, and the clients it sends are the whole list.


### Who may do what

Two resources beside the node's: `nameserver` - read, how the name server
stands, its records, zones and DNS clients; edited, the same - and
`dnsquery`, run: asking over SSH. Three roles beside the node's viewer and
administrators: `operator`, who reads everything and asks the name and time
servers, `hostmaster`, who reads everything and changes the records, zones and
DNS clients, and `dnsclient`, an account that asks over SSH and nothing else.


### Where things are

| | |
|---|---|
| `DNSServerCLI/` | the command line: the name server's own switches, and its lines of what the console says at a start |
| `libs/DNSServer/` | the DNS server itself - its settings, its records, primary and secondary zones, multi-message AXFR and NOTIFY, UDP RRL and metrics, Hermod's server around them, DNS over SSH and its clients, its JSON API, what can be typed at it (`dnsServer`, `records`, `aRecords`, `aaaaRecords`, `txtRecords`, `cnameRecords`, `mxRecords`, `srvRecords`, `ptrRecords`, `caaRecords`, `tlsaRecords`, `sshfpRecords`, `svcbRecords`, `httpsRecords`, `zones`, `dnsClients`) - and its tests |
| `libs/DNSServer/DNSServer/Frontend/` | the web interface: TypeScript and SCSS, bundled by webpack |
| `libs/WWCP_Node/` | what every one of these programs shares: the configuration file, the log, name resolution and the time, the certificate store, who may sign in, the command line over SSH, and the switches, the usage and the banner every node has |
| `libs/WWCP_Core/` | of WWCP Core only WWCP_CoreData, which WWCP_Node builds on |
| `libs/Hermod/` | the network below all of them: HTTP, TLS, SSH and DNS |
| `libs/Norn/` | NTS and NTP, with which the node checks its clock |
| `libs/Styx/`, `libs/Urdr/` | the basics below that, and time stamps (RFC 3161) |
| `libs/MetrologicalCBOR.NET/`, `libs/COSE.NET/`, `libs/TOTP.NET/` | what Styx, WWCP_Core and Hermod need beside them: CBOR with units, signatures, one-time passwords |
| `.github/workflows/` | what runs on every push, and what runs at night |
| `.github/scripts/` | the start both of them make: the server asked for its web interface, its JSON API, SSH, and DNS over UDP, TCP and SSH |


### Its tests

```
dotnet test libs/DNSServer/DNSServerTests/DNSServerTests.csproj
```

A DNS server started on the loopback address, told at its console and over
its JSON API what to answer, and asked over UDP and TCP as any resolver would:
an A record added is answered at once and written to the file, twice the same
is refused, the RRset shares its TTL, one address and then the whole name
removed, the records answered again after a restart, what is no address, TTL
or name refused, a record in the file that cannot be read is no start, an
operator may look but not change, a hostmaster may change; MX, SRV and PTR
records - a PTR record for an IPv4 and an IPv6 address - answered as added,
kept over a restart and removed by the name they point to; a zone with the
SOA and NS records it makes, its negative answers authoritative and with its
SOA, a name above it refused, its serial counted on by a change and kept over
a restart, zones within each other, and what cannot be a zone refused; a zone
transferred - AXFR and IXFR, over TCP, truncated over UDP - by address and by
TSIG key with its answer signed back, refused to anybody else, its secondaries
told of each new serial and a NOTIFY not answered sent again; asked
over SSH by a DNS client with its own key and by an account with `dnsquery`,
a stranger, a client switched off and an operator turned away, a client taken
out ended at once - and WWCP_Node's conformance suite asked of a DNS server,
its web interface among it. Nothing
in them leaves the machine. The web interface's own tests - its pages drawn
against a stand-in server, and the rules every page of every kind of node is
held to - are run by node, in `libs/DNSServer/DNSServer/Frontend`:

```
npm run typecheck
npm run typecheck:test
npm test
```

**CI** runs them on every push, beside the node's own tests, on Windows and on
Debian 13; on Debian it then starts the server with records, a zone and a DNS
client in its file and asks it: `/` must be the embedded web interface, the
JSON API must be shut to anybody not signed in, SSH must answer, `dig` must
get the records over UDP and TCP, the SOA and NS records of the zone, and an
authoritative NXDOMAIN with the zone's SOA for a name without one, the zone
as a secondary transfers it - its SOA first and last - and
OpenSSH's `ssh -s` the A record over the subsystem `dns@open.charging.cloud`,
as a DNS client with a key of its own. **Nightly** runs every test of every
library at the commits pinned here - but for those that ask real name
and time servers on the Internet - starts the server the same way, says which
packages have known vulnerabilities, and builds and tests once more with every
library at its newest commit, to say what advancing them would cost.


## Your participation

This software is Open Source under the **Affero GPL 3.0 license**.
We appreciate your participation in this ongoing project, and your help to
improve it and the e-mobility ICT in general. If you find bugs, want to
request a feature or send us a pull request under the Affero GPL 3.0 (or a
compatible free and open-source license), feel free to use GitHub issues and
pull requests.
