param([int]$Port=45671,[ValidateSet(0,1)][int]$Animal=0,[switch]$Verify,[switch]$Classic)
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
    $hello=Send-Json @{type='hello';version=$(if($Classic){1}else{3});animal=$Animal}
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
    if (!$Classic) {
        if ($v.signals.Count -ne 178) {throw '178 Basissignale erwartet'}
        $schema=Send-Json @{type='schema'}
        if ($schema.zones.Count -ne 28 -or $v.touch.Count -ne 5*$schema.zones.Count) {throw 'Tastschema passt nicht zur Beobachtung'}
        $muscles=[float[]]::new(42)
        $muscles[0]=0.5
        $muscles[1]=0.4
        1..8 | ForEach-Object {Advance @{muscles=$muscles;stand=0}}
        if ($Verify -and $v.PSObject.Properties.Name -contains 'sources') {throw 'Globale Quelldaten'}
        Write-Output ("Episode {0}, Tick {1}, 42 Aktivierungen, {2} Basiswerte und {3} Tastwerte" -f $v.episode,$v.tick,$v.signals.Count,$v.touch.Count)
        return
    }
    $initial=$v
    1..6 | ForEach-Object {Advance @{forward=0.35}}
    1..6 | ForEach-Object {Advance @{kind='idle'}}
    if ($Verify -and (Act $initial @{kind='idle'}).reason -ne 'wrong_tick') {throw 'stale tick'}
    Work @{kind='collect';resource='lehm';amount=2}
    Work @{kind='craft';template='brick';recipe='Lehm'}
    Work @{kind='rotateZ'}
    Work @{kind='build'}
    Write-Output ("Episode {0}, Tick {1}, sichtbare Bauteile {2}" -f $v.episode,$v.tick,$v.blocks.Count)
} finally { $client.Dispose() }
