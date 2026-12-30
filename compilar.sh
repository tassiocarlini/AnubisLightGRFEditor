#!/bin/sh
# Gera o programa para .NET Framework 4.8 com o Roslyn do SDK do .NET 8.
cd "$(dirname "$0")"; mkdir -p saida
CSC="dotnet $(ls -d /usr/lib/dotnet/sdk/*/Roslyn/bincore/csc.dll | tail -1)"
API=/usr/lib/mono/4.8-api
OPC="-nologo -noconfig -nostdlib+ -langversion:12 -nullable:enable -deterministic+ -optimize+ -debug- -warnaserror+ -utf8output"
REF="-r:$API/mscorlib.dll -r:$API/System.dll -r:$API/System.Core.dll -r:$API/System.Web.Extensions.dll -resource:Dados/base.txt.gz,base.txt.gz -resource:Dados/marcadores.bin,marcadores.bin"
$CSC $OPC $REF -out:saida/Testes.exe Motor/*.cs Testes/*.cs || exit 1
[ -n "$(ls Janela/*.cs 2>/dev/null)" ] && $CSC $OPC $REF -r:$API/System.Drawing.dll -r:$API/System.Windows.Forms.dll -target:winexe -platform:anycpu \
  -win32manifest:Janela/app.manifest -win32icon:Janela/icone.ico -out:saida/AnubisLightGRFEditor.exe Motor/*.cs Janela/*.cs
true
