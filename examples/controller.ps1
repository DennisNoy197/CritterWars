param([int]$Port=45671,[ValidateSet(0,1)][int]$Animal=0,[switch]$Verify)
$ErrorActionPreference='Stop'
$client=[Net.Sockets.TcpClient]::new('127.0.0.1',$Port)
$client.NoDelay=$true
$client.ReceiveTimeout=6000
$stream=$client.GetStream()
$utf8=[Text.UTF8Encoding]::new($false)
$reader=[IO.StreamReader]::new($stream,$utf8)
$writer=[IO.StreamWriter]::new($stream,$utf8)
$writer.AutoFlush=$true
function Send-Json($message) {
    $writer.WriteLine((ConvertTo-Json -Compress -Depth 10 $message))
    $line=$reader.ReadLine()
    if (!$line) {throw 'Verbindung beendet'}
    ConvertFrom-Json -InputObject $line
}
function Observe { Send-Json @{type='observe';template='brick';recipe='Lehm'} }
function Act($view,$command) {
    Send-Json @{type='action';episode=$view.episode;tick=$view.tick;action=$command}
}
try {
    $hello=Send-Json @{type='hello';version=1;animal=$Animal}
    if ($hello.type -ne 'welcome') {throw $hello.reason}
    if (!$hello.synchronous) {throw 'Das Beispiel verwendet --headless --sync --controllers 1.'}
    $v=Observe
    if ($Verify) {
        $writer.WriteLine('{broken')
        if (($reader.ReadLine() | ConvertFrom-Json).reason -ne 'invalid_message') {throw 'JSON validation'}
        if ((Act $v @{axes=@(3)}).reason -ne 'invalid_action') {throw 'actuator limits'}
        if ((Send-Json @{type='reset'}).reason -ne 'unknown_message') {throw 'clock isolation'}
    }
    function Advance($command) {
        $before=$script:v
        $result=Act $before $command
        if ($result.type -ne 'accepted') {throw $result.reason}
        $script:v=Observe
        if ($script:v.tick -ne $before.tick+1) {throw 'Beispiel benötigt genau einen externen Controller.'}
    }
    function Work($command) {
        Advance $command
        while ($script:v.job) { Advance @{kind='idle'} }
        if ($script:v.status.state -ne 'succeeded') {throw ($script:v.status | ConvertTo-Json -Compress)}
        Write-Output ("Tick {0}: {1}" -f $script:v.tick,$script:v.status.kind)
    }
    $initial=$v
    1..6 | ForEach-Object {Advance @{forward=0.35}}
    1..6 | ForEach-Object {Advance @{kind='idle'}}
    if ($Verify -and (Act $initial @{kind='idle'}).reason -ne 'wrong_tick') {throw 'stale tick'}
    Work @{kind='collect';resource='lehm';amount=2}
    Work @{kind='craft';template='brick';recipe='Lehm'}
    Work @{kind='build';template='brick';recipe='Lehm';slot='base';anchor=$v.anchor.id}
    Write-Output ("Episode {0}, Tick {1}, sichtbare Bauteile {2}" -f $v.episode,$v.tick,$v.blocks.Count)
} finally { $client.Dispose() }
