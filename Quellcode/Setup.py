from pathlib import Path
import sys, hashlib, subprocess, uuid, xml.etree.ElementTree as ET
from xml.sax.saxutils import quoteattr
root=Path(__file__).resolve().parent
base=Path(sys.argv[1]).resolve()
out=base.parent/('Setup-'+uuid.uuid4().hex[:8])
out.mkdir()
def guid(key):return str(uuid.uuid5(uuid.UUID("EEE0A9E1-1DC1-40D5-9EC7-B8F39AC6A57A"),key))
files={p.relative_to(base).as_posix():hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(base.rglob('*')) if p.is_file() and p.suffix.lower()!='.pdb'}
if not {'SaarOSS-Video-Studio.exe','SaarOSS.Analysis.dll','Handbuch.html','SaarOSS-Sprache.exe'}<=set(files):raise ValueError("Build unvollständig")
setup="SaarOSS-Video-Studio-Pro-1.0.0-RC4-Community-x64"
header=r'''<Wix xmlns="http://wixtoolset.org/schemas/v4/wxs" xmlns:ui="http://wixtoolset.org/schemas/v4/wxs/ui">
<Package Id="SaarOSS.VideoStudio.Community.RC4" Name="SaarOSS Video Studio Pro 1.0 RC4 Community" Manufacturer="SaarOSS.de - Michael Nicola" Version="1.0.0" Language="1031" Codepage="1252" Scope="perUser" InstallerVersion="500" UpgradeCode="16D22499-DE8E-4DF2-9612-A3874EBC8190">
<SummaryInformation Description="SaarOSS Video Studio Pro 1.0 RC4 Community" Manufacturer="SaarOSS.de - Michael Nicola" />
<MediaTemplate EmbedCab="yes" CompressionLevel="medium"/>
<MajorUpgrade Schedule="afterInstallInitialize" DowngradeErrorMessage="Eine neuere Version ist bereits eingerichtet."/>
<Icon Id="StudioIcon" SourceFile="!(bindpath.code)\src\Studio.ico"/>
<Property Id="ARPPRODUCTICON" Value="StudioIcon"/>
<Property Id="ARPHELPLINK" Value="https://saaross.de/"/>
<StandardDirectory Id="LocalAppDataFolder"><Directory Id="INSTALLFOLDER" Name="SaarOSS Video Studio Pro 1.0 RC4 Community">
<Directory Id="SamplesRC" Name="Beispiele"/><Directory Id="ToolsRC" Name="Werkzeuge"/>
</Directory></StandardDirectory>
<StandardDirectory Id="ProgramMenuFolder"/><StandardDirectory Id="DesktopFolder"/>
<ui:WixUI Id="WixUI_Minimal"/>
<WixVariable Id="WixUILicenseRtf" Value="Hinweise.rtf"/>
<Feature Id="Studio" Title="SaarOSS Video Studio Pro" Level="1"><ComponentGroupRef Id="AllFiles"/></Feature>
</Package>
<Fragment><ComponentGroup Id="AllFiles">
'''
parts=[header]
for rel in files:
 p=Path(rel)
 d={'.':'INSTALLFOLDER','Beispiele':'SamplesRC','Werkzeuge':'ToolsRC'}[p.parent.as_posix()]
 ident='F'+hashlib.sha256(rel.encode()).hexdigest()[:20]
 parts.append(f'<Component Id="C{ident}" Directory="{d}" Guid="{guid(rel)}">')
 parts.append(f'<File Id="{ident}" Source={quoteattr("!(bindpath.input)"+chr(92)+str(p))} KeyPath="no"/>')
 parts.append(f'<RegistryValue Root="HKCU" Key="Software\\SaarOSS\\VideoStudioCommunityRC4\\Components" Name="{ident}" Type="integer" Value="1" KeyPath="yes"/>')
 if rel=='SaarOSS-Video-Studio.exe':
  parts.append(f'<Shortcut Id="StartStudio" Directory="ProgramMenuFolder" Name="SaarOSS Video Studio Pro 1.0 RC4 Community" Target="[#{ident}]" WorkingDirectory="INSTALLFOLDER" Icon="StudioIcon" Description="SaarOSS Video Studio Pro öffnen"/>')
  parts.append(f'<Shortcut Id="DesktopStudio" Directory="DesktopFolder" Name="SaarOSS Video Studio Pro 1.0 RC4 Community" Target="[#{ident}]" WorkingDirectory="INSTALLFOLDER" Icon="StudioIcon" Description="SaarOSS Video Studio Pro mit Smart Encoder"/>')
  for folder in ('INSTALLFOLDER','SamplesRC','ToolsRC'):
   parts.append(f'<RemoveFolder Id="Remove{folder}" Directory="{folder}" On="uninstall"/>')
 parts.append('</Component>')
parts.append('</ComponentGroup></Fragment></Wix>')
(out/'Studio.wxs').write_text('\n'.join(parts),'utf-8')
(out/'Hinweise.rtf').write_text(r'''{\rtf1\ansi\ansicpg1252\deff0{\fonttbl{\f0 Segoe UI;}}\f0\fs20\b SaarOSS Video Studio Pro 1.0 RC4 Community\par\b0 Community Edition  /  Windows x64\par\par
SaarOSS.de - Michael Nicola\par Programmiert von ChatGPT (OpenAI)\par\par
\b Vor der Einrichtung\b0\par
Bitte alle Studio-Fenster schliessen. Ben\'f6tigt werden die .NET Desktop Runtime 10 x64 sowie lokale FFmpeg- und FFprobe-Programme. Instant Replay nutzt NVIDIA HEVC-NVENC.\par\par
Die Einrichtung gilt f\'fcr dein Benutzerkonto. Desktop und Startmen\'fc erhalten eigene RC4-Verkn\'fcpfungen. Fruehere und private Ausgaben bleiben erhalten. Der Smart-Export verwendet die gepr\'fcften lokalen Videowerkzeuge von Videowerkzeuge.exe oder Smart Encoder 0.7.0. Die portable Ausgabe bleibt erhalten. Einstellungen und Sicherungsverlauf werden mit der bisherigen Version geteilt.\par\par
Sichere deine Projekte und Originalmedien separat. Die Hinweise und Lizenzen der mitgelieferten Komponenten findest du unter NAudio-Lizenz.txt und Whisper-Lizenz.txt.\par}''','ascii')
subprocess.run(['wix','build','Studio.wxs','-arch','x64','-culture','de-DE','-ext','WixToolset.UI.wixext','-bindpath','input='+str(base),'-bindpath','code='+str(root),'-pdbtype','none','-o',setup+'.msi'],cwd=out,check=True)
msi=out/(setup+'.msi')
subprocess.run(['wix','msi','decompile','-x','Kontrolle','-o','Kontrolle.wxs',msi.name],cwd=out,check=True)
if len(list((out/'Kontrolle'/'File').iterdir()))!=len(files):raise ValueError("Dateizahl")
for rel,h in files.items():
 file=out/'Kontrolle'/'File'/('F'+hashlib.sha256(rel.encode()).hexdigest()[:20])
 if hashlib.sha256(file.read_bytes()).hexdigest()!=h:raise ValueError(rel)
msi.with_suffix('.msi.sha256').write_text(hashlib.sha256(msi.read_bytes()).hexdigest()+'  '+msi.name+'\n','ascii')
print('MSI OK',len(files),'Dateien geprueft',msi,flush=True)

