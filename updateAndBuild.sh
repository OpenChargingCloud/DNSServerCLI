#!/bin/bash
#
# Pull everything and build it.

set -e

cd "$(dirname "$0")"

git pull --ff-only
git submodule update --init --recursive
git submodule foreach git checkout master
git submodule foreach git pull
# The .NET build runs npm ci and npm run build for the web interface whenever
# its inputs changed, and embeds the bundle into DNSServer.dll.
#dotnet build DNSServerCLI.slnx --configuration Release
dotnet build DNSServerCLI.slnx
