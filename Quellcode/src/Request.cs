using System.Text.RegularExpressions;
namespace Studio;
internal record Request(bool Pauses=false,int Blend=0,int Height=0,int Cq=0,int Look=0)
{
    internal static string ForChat(string text)=>
        "Formuliere meinen Wunsch für SaarOSS Video Studio als eine einzige Zeile. Keine Erläuterung, kein Markdown. Format mit genau sechs Feldern, getrennt durch |. "+
        "Die Standardzeile lautet SAAROSS1|NEIN|0|0|0|0. Ersetze nur gewünschte Felder. "+
        "Feld 1 immer SAAROSS1. Feld 2 Leerlauf oder langweilige Stellen suchen JA oder NEIN. "+
        "Feld 3 Übergang 0, WEICH, WISCHEN oder SCHWARZ. Feld 4 Bildhöhe 0, 720, 1080 (Full HD), 1440 oder 2160 (4K). "+
        "Feld 5 Qualitätsziel 0, 14, 16, 18 oder 23. Feld 6 Look 0, KINO, SCHWARZWEISS oder SEPIA. 0 bedeutet unverändert. "+
        "Keine Dateinamen oder Befehle. Beispiel für Pausen und weiche Übergänge in 1440p ist SAAROSS1|JA|WEICH|1440|0|0.\nMein Wunsch\n"+text.Trim();
    internal static Request Parse(string answer){
        static InvalidDataException Bad()=>new("Keine gültige Antwort. Bitte nur die Zeile ab SAAROSS1 kopieren und erneut einfügen.");
        if(answer.Length>512)throw Bad();
        var s=answer.Trim().Trim('`').Trim().ToUpperInvariant();
        if(s.Contains('\n')||s.Contains('\r'))throw Bad();
        var f=s.Split('|',StringSplitOptions.TrimEntries);
        if(f.Length!=6||f[0]!="SAAROSS1")throw Bad();
        return new(f[1] switch{"JA"=>true,"NEIN"=>false,_=>throw Bad()},
            f[2] switch{"WEICH"=>1,"SCHWARZ"=>2,"WISCHEN"=>4,"0"=>0,_=>throw Bad()},
            f[3] switch{"0"=>0,"720"=>720,"1080"=>1080,"1440"=>1440,"2160"=>2160,_=>throw Bad()},
            f[4] switch{"0"=>0,"14"=>14,"16"=>16,"18"=>18,"23"=>23,_=>throw Bad()},
            f[5] switch{"KINO"=>1,"SCHWARZWEISS" or "SCHWARZWEIß"=>2,"SEPIA"=>8,"0"=>0,_=>throw Bad()});
    }
    internal static Request Basic(string text){
        string s=text.ToLowerInvariant();
        bool Match(string pattern)=>Regex.IsMatch(s,pattern,RegexOptions.NonBacktracking);
        if(Match(@"\b(kein\w*|ohne|nicht|nie)\b"))return new();
        return new(Match(@"pausen|pause\b|langweilig|stillstand|ruhige stellen|leerlauf|leere stellen|ladebild|wartezeit|nichts passiert|unbewegte|stehende bilder|stillsteh|nichts los"),
            Match("wisch")?4:Match("schwarzblende|durch schwarz|blende durch schwarz")?2:Match("weiche blenden|weich.*überg|überblend|übergaenge|übergänge|übergang|crossfade|sanft.*verbinde|verbinde.*sanft")?1:0,
            Match(@"\b(2160p?|4k|uhd)\b")?2160:Match(@"\b(1440p?|wqhd|qhd)\b")?1440:Match(@"\b(1080p?|full ?hd)\b")?1080:Match(@"\b720p?\b")?720:0,
            Match(@"cq\s*14\b")?14:Match(@"cq\s*16\b")?16:Match(@"cq\s*18\b")?18:Match(@"cq\s*23\b")?23:0,
            Match("schwarz[ -]?weiß|schwarzweiss|graustufen|monochrom")?2:Match("kino|filmlook")?1:Match("sepia")?8:0);
    }
}