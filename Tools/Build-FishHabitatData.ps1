param([Parameter(Mandatory=$true)][string]$CollectionCsv, [Parameter(Mandatory=$true)][string]$FisheryCsv)
$ErrorActionPreference = 'Stop'
# Both supplied public datasets use CP949. No third-party packages are required.
Add-Type -TypeDefinition @'
using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
public class HabitatCell { public int species, season, count; public float latitude, longitude; }
public class RearingReference { public int species, samples; public float minimum, median, maximum; }
public class HabitatImport {
 public string version = "fish-habitat-v1";
 public string collectionSource, fisherySource, collectionSha256, fisherySha256;
 public int collectionRows, mappedRows, distinctEvents, invalidMappedRows, fisheryRows;
 public HabitatCell[] cells; public RearingReference[] rearing;
 static readonly string[] Patterns = {"오징어$", "(다랑어|참치)$", "고등어$", "^(대구|참대구|명태)$", "새우$", "게$", "멸치$", "전갱이$", "^(넙치|광어)$", "(복|복어)$", "아귀$", "^(참조기|조기|부세|보구치|수조기)$", "^(우럭|조피볼락)$", "(가자미|도다리)$"};
 static int Kind(string name) { for(int i=0;i<Patterns.Length;i++) if(Regex.IsMatch(name.Trim(),Patterns[i])) return i; return -1; }
 static IEnumerable<string[]> Rows(string path) {
  using(var reader=new StreamReader(path,Encoding.GetEncoding(949))) {
   var row=new List<string>(); var field=new StringBuilder(); bool quoted=false;
   int ch; while((ch=reader.Read())>=0) {
    char c=(char)ch;
    if(c=='"') { if(quoted && reader.Peek()=='"') {field.Append('"');reader.Read();} else quoted=!quoted; }
    else if(!quoted && c==',') {row.Add(field.ToString());field.Length=0;}
    else if(!quoted && (c=='\r'||c=='\n')) { if(c=='\r' && reader.Peek()=='\n') reader.Read();row.Add(field.ToString());field.Length=0;yield return row.ToArray();row.Clear(); }
    else field.Append(c);
   }
   if(field.Length>0 || row.Count>0) {row.Add(field.ToString());yield return row.ToArray();}
  }
 }
 static int Column(string[] header,string name) { for(int i=0;i<header.Length;i++) if(header[i].Trim()==name) return i; throw new Exception("Missing CSV column: "+name); }
 public static HabitatImport Build(string collection,string fishery) {
  var result=new HabitatImport();var cells=new Dictionary<string,HabitatCell>();var seen=new HashSet<string>();bool header=true;
  int n=0,d=0,lat=0,lon=0,country=0;
  foreach(var row in Rows(collection)) {
   if(header){n=Column(row,"국명");d=Column(row,"채집일");lat=Column(row,"위도");lon=Column(row,"경도");country=Column(row,"국가");header=false;continue;}
   result.collectionRows++; if(row.Length<=Math.Max(country,Math.Max(lat,lon)))continue;
   int kind=Kind(row[n]); if(kind<0)continue;
   double la,lo;var month=Regex.Match(row[d],@"\d{4}[-./](\d{1,2})");int m;
   if(row[country]!="대한민국" || !month.Success || !int.TryParse(month.Groups[1].Value,out m) || m<1 || m>12 ||
    !double.TryParse(row[lat],NumberStyles.Float,CultureInfo.InvariantCulture,out la)||!double.TryParse(row[lon],NumberStyles.Float,CultureInfo.InvariantCulture,out lo)||la<32||la>39||lo<124||lo>132){result.invalidMappedRows++;continue;}
   result.mappedRows++;
   // Collapse multiple specimens of the same taxon collected at the same site/date.
   string eventId=kind+"|"+row[n]+"|"+row[d]+"|"+Math.Round(la,3)+"|"+Math.Round(lo,3);
   if(!seen.Add(eventId))continue;
   int season=m>=3&&m<=5?0:m>=6&&m<=8?1:m>=9&&m<=11?2:3;
   int y=(int)Math.Floor(la*2),x=(int)Math.Floor(lo*2);string key=kind+"/"+season+"/"+y+"/"+x;
   HabitatCell cell;if(!cells.TryGetValue(key,out cell)){cell=new HabitatCell{species=kind,season=season,latitude=y*.5f+.25f,longitude=x*.5f+.25f};cells.Add(key,cell);}cell.count++;
  }
  result.distinctEvents=seen.Count;var list=new List<HabitatCell>(cells.Values);
  list.Sort((a,b)=> {int c=a.species.CompareTo(b.species);if(c!=0)return c;c=a.season.CompareTo(b.season);if(c!=0)return c;c=a.latitude.CompareTo(b.latitude);return c!=0?c:a.longitude.CompareTo(b.longitude);});result.cells=list.ToArray();
  var temperatures=new List<float>[14];for(int i=0;i<14;i++)temperatures[i]=new List<float>();header=true;int t=0;
  foreach(var row in Rows(fishery)) {
   if(header){n=Column(row,"품종명");t=Column(row,"사육 수온");header=false;continue;}
   result.fisheryRows++;if(row.Length<=Math.Max(n,t))continue;int kind=Kind(row[n]);if(kind<0)continue;
   float value;if(float.TryParse(row[t],NumberStyles.Float,CultureInfo.InvariantCulture,out value)&&value>0&&value<40)temperatures[kind].Add(value);
  }
  var refs=new List<RearingReference>();for(int i=0;i<14;i++){var values=temperatures[i];if(values.Count==0)continue;values.Sort();refs.Add(new RearingReference{species=i,samples=values.Count,minimum=values[0],median=values[values.Count/2],maximum=values[values.Count-1]});}result.rearing=refs.ToArray();return result;
 }
}
'@
$result = [HabitatImport]::Build((Resolve-Path -LiteralPath $CollectionCsv).Path, (Resolve-Path -LiteralPath $FisheryCsv).Path)
$result.collectionSource = Split-Path -Leaf $CollectionCsv
$result.fisherySource = Split-Path -Leaf $FisheryCsv
$result.collectionSha256 = (Get-FileHash -LiteralPath $CollectionCsv -Algorithm SHA256).Hash
$result.fisherySha256 = (Get-FileHash -LiteralPath $FisheryCsv -Algorithm SHA256).Hash
$destination = Join-Path $PSScriptRoot '../Assets/Resources/KoreanCoast/FishHabitat.json'
[System.IO.File]::WriteAllText($destination, ($result | ConvertTo-Json -Depth 8), (New-Object System.Text.UTF8Encoding($false)))
$result | Select-Object collectionRows,mappedRows,distinctEvents,invalidMappedRows,fisheryRows,@{Name='cells';Expression={$_.cells.Length}},@{Name='rearingSpecies';Expression={$_.rearing.Length}}
