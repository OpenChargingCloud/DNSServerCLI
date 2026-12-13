# DNSServerCLI as a systemd service

These steps set up the DNS server on a Linux machine with systemd. It then:

* starts at boot,
* is restarted if it crashes,
* tells systemd when it is ready,
* writes its log into the journal.

The commands below are for that Linux machine.


## What the service does

* **`Type=notify`.** The server tells systemd `READY=1` once DNS, the web
  interface and SSH answer. `systemctl start`, and every unit ordered after
  it, waits for that and not just for the process to exist. When it is told
  to stop, it says `STOPPING=1`. `systemctl status` shows a status line.
* **The watchdog.** With `WatchdogSec=` in the unit, the server checks in at
  half that interval. If the check-ins stop, systemd restarts it.
* **The journal.** Every line carries its priority, so
  `journalctl -u dnsservercli -p warning` shows warnings and worse. Lines
  have no timestamp of their own, because the journal keeps one, to the
  microsecond.
* **Its own files.** The configuration, accounts, certificates and SSH host
  key go to `/var/lib/dnsservercli`. The log files go to
  `/var/log/dnsservercli`. Both directories belong to the service alone.
* **No prompt.** systemd gives the server no terminal. Its command line is
  served over SSH only, on port 22362 by default.
* **Hardening.** It runs as a user made for it (`DynamicUser=yes`) and sees
  the rest of the system read-only. Its only capability is
  `CAP_NET_BIND_SERVICE`, for port 53. With the socket unit it needs no
  capability for 53 at all.


## 1. Build it

The build needs the .NET 11 SDK and Node 22 or newer, because the web
interface is built along with the server. Build on any machine that has them.
The target machine needs only the .NET 11 runtime.

```
git clone --recurse-submodules https://github.com/OpenChargingCloud/DNSServerCLI.git
cd DNSServerCLI
dotnet publish DNSServerCLI --configuration Release --runtime linux-x64 --output publish/dnsservercli
```

Use `--runtime linux-arm64` for an ARM machine. Add `--self-contained` for a
machine without the .NET runtime.

Copy the result to the target machine:

```
sudo mkdir -p /opt/dnsservercli
sudo cp -r publish/dnsservercli/. /opt/dnsservercli/
```


## 2. Bring your SSH key

At its first start, the server creates the account `root`. If it is given no
key for it, it makes one up. It then writes the private key and the password
to `/var/lib/dnsservercli/first-start.txt`, which you read once and delete.
It is simpler to bring your own key:

```
sudo mkdir -p /etc/dnsservercli
sudo cp ~/.ssh/id_ed25519.pub /etc/dnsservercli/root.pub
```

The password is still made up, and still written to `first-start.txt`.


## 3. Write the unit

`--systemd-unit` writes the unit to stdout instead of starting the server.
Every other switch on the same command line ends up on the unit's
`ExecStart=` line:

```
/opt/dnsservercli/cloud.charging.open.DNSServer --systemd-unit \
    --authorize-ssh-key root=/etc/dnsservercli/root.pub \
  | sudo tee /etc/systemd/system/dnsservercli.service
```

`--any` serves the web interface and SSH on every address of the machine, not
only on 127.0.0.1. `--dns-port`, `--listen`, `--no-udp`, `--no-tcp`, `--dot`,
`--doh`, `--forward`, `--rate-limit` and `--max-tcp-connections` work as at a
terminal; when `--dot` (port 853) or `--doh` (port 443) uses a port below 1024,
`--systemd-unit` grants `CAP_NET_BIND_SERVICE` automatically. Look at the unit
before you go on. The comments at its top say the same as this page, in short.

To turn the watchdog on, uncomment `WatchdogSec=30s` in the unit.


## 4. Port 53: systemd binds it, or the server does

There are two ways, and the first is better.

**a) Socket unit.** systemd binds port 53, and the web and SSH ports, and
hands the sockets to the server. `--systemd-socket` writes the unit. Give it
the same switches as in step 3:

```
/opt/dnsservercli/cloud.charging.open.DNSServer --systemd-socket \
  | sudo tee /etc/systemd/system/dnsservercli.socket
```

It writes `ListenDatagram=53` and `ListenStream=53` for DNS, on the port of
`--dns-port` and the address of `--listen`, with every address as the
default. `--no-udp` or `--no-tcp` leave out the matching line. The web
interface and SSH listen on 127.0.0.1, or on every address with `--any`.

The server takes each socket by its port, and the journal says which it took
(`DNS over UDP answers on the socket(s) systemd handed over: …`). It binds
no DNS port of its own and needs no capability for 53. The ports also stay
bound while the server restarts, so queries that arrive in the meantime wait
in the socket instead of being refused. An IPv4 client on a socket of both
families is seen as itself, not as `::ffff:a.b.c.d`. That matters for the
addresses a zone is transferred to. A port that `configuration.json` sets
differently from the switches needs its own line in the socket unit.

**b) Without the socket unit.** The server binds 53 itself. The unit from
step 3 already grants it `CAP_NET_BIND_SERVICE` for that.

**systemd-resolved** holds 127.0.0.53:53, and a wildcard on port 53 is refused
while it does. Either turn its stub listener off:

```
sudo sed -i 's/^#\?DNSStubListener=.*/DNSStubListener=no/' /etc/systemd/resolved.conf
sudo systemctl restart systemd-resolved
```

or have DNS listen on one address of the machine only: put
`--listen <address>` on the command lines of steps 3 and 4.


## 5. Start it

With the socket unit:

```
sudo systemctl daemon-reload
sudo systemctl enable --now dnsservercli.socket dnsservercli.service
```

Without it:

```
sudo systemctl daemon-reload
sudo systemctl enable --now dnsservercli.service
```

Then check that it runs and answers:

```
systemctl status dnsservercli
journalctl -u dnsservercli -f
dig @127.0.0.1 www.example.org
```

Read the password of the first start once, then delete the file:

```
sudo cat /var/lib/dnsservercli/first-start.txt
sudo rm /var/lib/dnsservercli/first-start.txt
```

Then sign in with your key:

```
ssh -p 22362 root@127.0.0.1
```

Records are added at that prompt, for example
`aRecords add www.example.org 192.0.2.10`, or on the Records page of the web
interface. Both write them to `/var/lib/dnsservercli/configuration.json`.


## Updating

```
sudo systemctl stop dnsservercli
sudo cp -r publish/dnsservercli/. /opt/dnsservercli/
sudo systemctl start dnsservercli
```

What the server keeps in `/var/lib/dnsservercli` stays across updates. With
the socket unit, port 53 stays bound during the update.

Write the units again, as in steps 3 and 4, if the switches of the server
changed. Then run `sudo systemctl daemon-reload`.

`sudo systemctl reload dnsservercli` makes the server read some files again
without a restart: the certificates, the connections, and the log file,
which is reopened for logrotate. The configuration file is not reloaded,
because its ports are held by sockets. A change there needs a restart.


## Removing it

```
sudo systemctl disable --now dnsservercli.service dnsservercli.socket
sudo rm /etc/systemd/system/dnsservercli.service /etc/systemd/system/dnsservercli.socket
sudo systemctl daemon-reload
sudo rm -rf /opt/dnsservercli /etc/dnsservercli
```

The data stays in `/var/lib/private/dnsservercli` and
`/var/log/private/dnsservercli` until you delete them yourself.


## Under the hood

The server does not use libsystemd. It speaks the protocol directly, through
environment variables, one datagram socket, and file descriptors from 3 up.
The code is in WWCP_Node, so every kind of node has it:

* [SystemdEnvironment](../libs/WWCP_Node/WWCP_Node/Systemd/SystemdEnvironment.cs)
  reads what systemd tells the process: `INVOCATION_ID`, `NOTIFY_SOCKET`,
  `WATCHDOG_USEC`, `JOURNAL_STREAM`, `STATE_DIRECTORY`, `LISTEN_FDS`.
* [SystemdNotifier](../libs/WWCP_Node/WWCP_Node/Systemd/SystemdNotifier.cs)
  sends `READY=1`, `STOPPING=1` and `WATCHDOG=1` (sd_notify).
* [SystemdSockets](../libs/WWCP_Node/WWCP_Node/Systemd/SystemdSockets.cs)
  takes over the sockets of a `.socket` unit (sd_listen_fds), and each
  listener takes its own by its port. The DNS server takes its UDP and TCP
  sockets with `HandedOverSocketsFor(Port, SocketType, What)` and hands them to
  Hermod as `DNSServerOptions.InheritedUDPUnicastSockets` and
  `InheritedTCPUnicastSockets`.
* [SystemdUnit](../libs/WWCP_Node/WWCP_Node/Systemd/SystemdUnit.cs) writes the
  units for `--systemd-unit` and `--systemd-socket`. DNSServerCLI adds its
  port with `MorePorts`, for the capability, and its socket lines with
  `MoreListens`.
