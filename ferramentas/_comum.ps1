# _comum.ps1 — funções usadas por todos os scripts da pasta ferramentas.
# Não rode este arquivo sozinho: os outros scripts carregam ele com
#   . (Join-Path $PSScriptRoot '_comum.ps1')

$ErrorActionPreference = 'Stop'
try { [Console]::OutputEncoding = [Text.Encoding]::UTF8 } catch {}

# Caminhos fixos do projeto
$Raiz       = Split-Path -Parent $PSScriptRoot
$Projeto    = Join-Path $Raiz 'Jogo'
$PastaLogs  = Join-Path $Projeto 'Logs'
$EditorLog  = Join-Path $env:LOCALAPPDATA 'Unity\Editor\Editor.log'

# Só o Unity 6.3 LTS. O 6.6 também está instalado no PC, mas não é usado neste projeto.
$UnityExe   = 'C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Unity.exe'

# adb (ponte com o celular) que vem junto com o Android Build Support do Unity 6.3.
$AdbExe     = 'C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe'
$ApkTeste   = Join-Path $Raiz 'Builds\jogo-teste.apk'

function Write-Titulo([string]$texto) {
    Write-Host ''
    Write-Host "== $texto ==" -ForegroundColor Cyan
}

# Caminho completo, com barras invertidas, sem barra no fim e em minúsculas (para comparar).
function ConvertTo-CaminhoNormal([string]$caminho) {
    if ([string]::IsNullOrWhiteSpace($caminho)) { return '' }
    $c = $caminho.Trim().Trim('"').Replace('/', '\')
    try { $c = [IO.Path]::GetFullPath($c) } catch {}
    return $c.TrimEnd('\').ToLowerInvariant()
}

# Valor de um argumento ("-nome valor" ou -nome "valor com espaço") numa linha de comando.
function Get-ArgumentoLinha([string]$linha, [string]$nome) {
    if (-not $linha) { return $null }
    $m = [regex]::Match($linha, "(?i)(?:^|\s)-$nome\s+(?:""([^""]*)""|(\S+))")
    if (-not $m.Success) { return $null }
    if ($m.Groups[1].Success) { return $m.Groups[1].Value }
    return $m.Groups[2].Value
}

# Processo do editor do Unity que está com ESTE projeto aberto (ou $null).
function Get-ProcessoEditor {
    $alvo = ConvertTo-CaminhoNormal $Projeto
    $processos = @(Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" -ErrorAction SilentlyContinue)
    foreach ($p in $processos) {
        $caminho = Get-ArgumentoLinha $p.CommandLine 'projectPath'
        if ($caminho -and (ConvertTo-CaminhoNormal $caminho) -eq $alvo) { return $p }
    }
    return $null
}

# Diz se o editor do Unity está aberto com este projeto.
function Test-EditorAberto {
    if ($null -ne (Get-ProcessoEditor)) { return $true }

    # O Unity segura este arquivo enquanto o projeto está aberto.
    $trava = Join-Path $Projeto 'Temp\UnityLockfile'
    if (-not (Test-Path $trava)) { return $false }
    try {
        $f = [IO.File]::Open($trava, 'Open', 'ReadWrite', 'None')
        $f.Close()
        return $false
    } catch {
        # O PowerShell embrulha o erro do .NET: procura a causa de verdade.
        $e = $_.Exception
        while ($e.InnerException -and -not ($e -is [IO.IOException]) -and -not ($e -is [UnauthorizedAccessException])) {
            $e = $e.InnerException
        }
        if ($e -is [IO.FileNotFoundException]) { return $false }
        # 0x80070020 = arquivo em uso por outro programa · 0x80070021 = parte do arquivo travada
        if ($e -is [IO.IOException] -and ($e.HResult -eq -2147024864 -or $e.HResult -eq -2147024863)) { return $true }
        throw "Não consegui conferir se o Unity está aberto (arquivo de trava $trava): $($e.Message)"
    }
}

# Log que o editor aberto está escrevendo: o do -logFile, se ele foi aberto com um; senão o Editor.log.
# Devolve $null quando o log vai para a tela do próprio editor ("-logFile -") e não há arquivo para ler.
function Get-LogDoEditorAberto {
    $p = Get-ProcessoEditor
    if ($p) {
        $log = Get-ArgumentoLinha $p.CommandLine 'logFile'
        if ($log -eq '-') { return $null }
        if ($log) { return $log }
    }
    return $EditorLog
}

# Abre um log em modo compartilhado (o Unity pode estar escrevendo nele) e devolve as linhas.
function Read-LinhasLog([string]$caminho) {
    $fs = [IO.File]::Open($caminho, 'Open', 'Read', 'ReadWrite')
    try {
        $leitor = New-Object IO.StreamReader($fs, [Text.Encoding]::UTF8)
        return ($leitor.ReadToEnd() -split "`r?`n")
    } finally {
        $fs.Close()
    }
}

# O log é de uma sessão do Unity aberta com este projeto? (confere a seção COMMAND LINE ARGUMENTS)
function Test-LogDoProjeto([string[]]$linhas) {
    $alvo = ConvertTo-CaminhoNormal $Projeto
    $limite = [Math]::Min($linhas.Length, 400)
    for ($i = 0; $i -lt $limite; $i++) {
        if (-not $linhas[$i].StartsWith('COMMAND LINE ARGUMENTS')) { continue }
        for ($j = $i + 1; $j -lt [Math]::Min($linhas.Length, $i + 60); $j++) {
            if ($linhas[$j].Trim() -match '^(?i)-projectpath$' -and $j + 1 -lt $linhas.Length) {
                return (ConvertTo-CaminhoNormal $linhas[$j + 1]) -eq $alvo
            }
            $valor = Get-ArgumentoLinha $linhas[$j] 'projectPath'
            if ($valor) { return (ConvertTo-CaminhoNormal $valor) -eq $alvo }
        }
    }
    return $false
}

# Roda o Unity 6.3 sem janela. Devolve o código de saída e o caminho do log.
function Invoke-UnityBatch {
    param(
        [string[]]$Argumentos = @(),
        [Parameter(Mandatory)][string]$NomeLog,
        [switch]$ComGraficos
    )
    if (-not (Test-Path $UnityExe)) {
        throw "Não achei o Unity 6.3 em: $UnityExe"
    }
    if (Test-EditorAberto) {
        throw 'O editor do Unity está aberto com este projeto. Feche o Unity antes de usar o terminal.'
    }
    New-Item -ItemType Directory -Force $PastaLogs | Out-Null
    $log = Join-Path $PastaLogs $NomeLog
    if (Test-Path $log) { Remove-Item $log -Force }

    $todos = @('-batchmode', '-projectPath', "`"$Projeto`"", '-logFile', "`"$log`"")
    if (-not $ComGraficos) { $todos += '-nographics' }
    $todos += $Argumentos

    $inicio = Get-Date
    $p = Start-Process -FilePath $UnityExe -ArgumentList $todos -Wait -PassThru -NoNewWindow
    $segundos = [int]((Get-Date) - $inicio).TotalSeconds
    return [pscustomobject]@{ Codigo = $p.ExitCode; Log = $log; Segundos = $segundos }
}

# Explicação curta, em português, dos erros e avisos mais comuns do compilador C#.
$ExplicacaoCodigos = @{
    'CS0006' = 'faltou um arquivo de biblioteca (DLL) que o projeto usa'
    'CS0019' = 'esse operador não funciona entre esses dois tipos'
    'CS0029' = 'tipo incompatível: não dá pra guardar esse valor nesse tipo'
    'CS0101' = 'já existe outro tipo com esse nome'
    'CS0102' = 'nome repetido dentro da mesma classe'
    'CS0103' = 'esse nome não existe aqui (variável ou método escrito errado?)'
    'CS0108' = 'esconde um membro herdado com o mesmo nome'
    'CS0111' = 'método repetido com os mesmos parâmetros'
    'CS0114' = 'esconde um método herdado (faltou override ou new)'
    'CS0117' = 'esse tipo não tem esse membro'
    'CS0120' = 'precisa de um objeto (o método não é estático)'
    'CS0122' = 'membro inacessível (é privado ou protegido)'
    'CS0161' = 'nem todo caminho do método devolve um valor'
    'CS0162' = 'código que nunca é executado'
    'CS0165' = 'variável usada antes de receber valor'
    'CS0168' = 'variável declarada e nunca usada'
    'CS0219' = 'variável recebe valor e nunca é usada'
    'CS0246' = 'tipo não encontrado (falta um using ou o nome está errado)'
    'CS0266' = 'conversão automática impossível (falta converter o tipo)'
    'CS0414' = 'campo privado recebe valor e nunca é lido'
    'CS0618' = 'usa algo obsoleto (a Unity mudou o nome ou o jeito de usar)'
    'CS0649' = 'campo que nunca recebe valor (vai ficar sempre vazio)'
    'CS1002' = 'falta ponto e vírgula'
    'CS1061' = 'esse objeto não tem esse campo ou método'
    'CS1501' = 'nenhuma versão do método aceita essa quantidade de argumentos'
    'CS1513' = 'falta fechar uma chave }'
    'CS7036' = 'faltou passar um argumento obrigatório'
}

# Transforma uma linha do log num erro/aviso de compilação (ou $null se a linha não for um).
function ConvertFrom-LinhaCompilacao([string]$linha) {
    # C# com arquivo e linha. O caminho pode ter parênteses, por isso o ".+?".
    $m = [regex]::Match($linha, '^(?<arq>.+?\.cs)\((?<lin>\d+),(?<col>\d+)\): (?<tipo>error|warning) (?<cod>CS\d+): (?<msg>.+)$')
    if ($m.Success) {
        return [pscustomobject]@{
            Tipo = $m.Groups['tipo'].Value; Arquivo = $m.Groups['arq'].Value.Replace('\', '/')
            Linha = [int]$m.Groups['lin'].Value; Codigo = $m.Groups['cod'].Value; Mensagem = $m.Groups['msg'].Value
        }
    }
    # C# sem arquivo (ex.: "error CS0006: Metadata file ... could not be found").
    $m = [regex]::Match($linha, '(?:^|: )(?<tipo>error|warning) (?<cod>CS\d+): (?<msg>.+)$')
    if ($m.Success) {
        return [pscustomobject]@{
            Tipo = $m.Groups['tipo'].Value; Arquivo = '(sem arquivo)'
            Linha = 0; Codigo = $m.Groups['cod'].Value; Mensagem = $m.Groups['msg'].Value
        }
    }
    # Shaders (o nome pode vir vazio quando o arquivo nem chegou a ser lido).
    $m = [regex]::Match($linha, '^Shader (?<tipo>error|warning) in ''(?<arq>[^'']*)'': (?<msg>.+)$')
    if ($m.Success) {
        return [pscustomobject]@{
            Tipo = $m.Groups['tipo'].Value; Arquivo = 'shader ' + $m.Groups['arq'].Value
            Linha = 0; Codigo = 'SHADER'; Mensagem = $m.Groups['msg'].Value
        }
    }
    return $null
}

# Lê um log do Unity e devolve os erros e avisos de compilação (C# e shaders), sem repetir.
#  - LogEncontrado: false se o log não existe ou está vazio (resultado não serve).
#  - CompilacaoTerminou / CompilacaoFalhou: só com -SoUltimaCompilacao (editor aberto).
function Read-MensagensCompilacao {
    param(
        [Parameter(Mandatory)][string]$CaminhoLog,
        [switch]$SoUltimaCompilacao
    )
    $resultado = [pscustomobject]@{
        LogEncontrado = $false; CompilacaoTerminou = $true; CompilacaoFalhou = $false
        Erros = @(); Avisos = @(); AvisosPacotes = @(); ShaderAntigos = @(); Linhas = @()
    }
    if (-not (Test-Path $CaminhoLog)) { return $resultado }
    $linhas = Read-LinhasLog $CaminhoLog
    $resultado.Linhas = $linhas
    if ($null -eq ($linhas | Where-Object { $_.Trim().Length -gt 0 } | Select-Object -First 1)) { return $resultado }
    $resultado.LogEncontrado = $true

    $inicio = 0
    if ($SoUltimaCompilacao) {
        # Começa no último pedido de compilação e exige o fim dela (Tundra build success/failed).
        for ($i = $linhas.Length - 1; $i -ge 0; $i--) {
            if ($linhas[$i].Contains('[ScriptCompilation] Requested script compilation')) { $inicio = $i; break }
        }
        $resultado.CompilacaoTerminou = $false
        for ($i = $inicio; $i -lt $linhas.Length; $i++) {
            if ($linhas[$i] -match '\*\*\* Tundra build (success|failed)') {
                $resultado.CompilacaoTerminou = $true
                $resultado.CompilacaoFalhou = ($Matches[1] -eq 'failed')
            }
        }
    }

    $vistos = @{}
    $erros = New-Object System.Collections.Generic.List[object]
    $avisos = New-Object System.Collections.Generic.List[object]
    $avisosPacotes = New-Object System.Collections.Generic.List[object]

    # Erros de C# valem só a partir da última compilação. Erros de shader de antes dela vão para
    # ShaderAntigos: o Unity só repete o erro quando importa o shader de novo, então não dá para
    # saber se ele ainda vale (pode ter sido corrigido) — quem chama decide (compilar.ps1 dá código 3).
    $shaderAntigos = New-Object System.Collections.Generic.List[object]
    for ($i = 0; $i -lt $linhas.Length; $i++) {
        $l = $linhas[$i].Trim()
        if ($l.Length -eq 0) { continue }
        $item = ConvertFrom-LinhaCompilacao $l
        if ($null -eq $item) { continue }
        if ($i -lt $inicio) {
            if ($item.Codigo -eq 'SHADER' -and $item.Tipo -eq 'error') { $shaderAntigos.Add($item) }
            continue
        }
        $item | Add-Member -NotePropertyName Dica -NotePropertyValue $ExplicacaoCodigos[$item.Codigo]

        $chave = "$($item.Tipo)|$($item.Arquivo)|$($item.Linha)|$($item.Codigo)|$($item.Mensagem)"
        if ($vistos.ContainsKey($chave)) { continue }
        $vistos[$chave] = $true

        $ehPacote = $item.Arquivo -match '(^|/)Library/PackageCache/' -or $item.Arquivo -match '^Packages/'
        if ($item.Tipo -eq 'error') { $erros.Add($item) }
        elseif ($ehPacote) { $avisosPacotes.Add($item) }
        else { $avisos.Add($item) }
    }
    $resultado.Erros = $erros.ToArray()
    $resultado.Avisos = $avisos.ToArray()
    $resultado.AvisosPacotes = $avisosPacotes.ToArray()
    $resultado.ShaderAntigos = $shaderAntigos.ToArray()
    return $resultado
}

# Mostra uma lista de mensagens de compilação em português.
function Write-Mensagens([object[]]$itens, [string]$rotulo, [ConsoleColor]$cor) {
    foreach ($it in $itens) {
        $onde = if ($it.Linha -gt 0) { "$($it.Arquivo), linha $($it.Linha)" } else { $it.Arquivo }
        Write-Host "  [$rotulo] $onde" -ForegroundColor $cor
        if ($it.Dica) { Write-Host "      O que é: $($it.Dica) ($($it.Codigo))" }
        Write-Host "      Mensagem original: $($it.Mensagem)" -ForegroundColor DarkGray
    }
}

# ---------- Celular (adb) ----------

# Roda um programa e devolve o código de saída e tudo que ele escreveu (saída normal + erros, juntos).
function Invoke-Programa {
    param([Parameter(Mandatory)][string]$Exe, [Parameter(Mandatory)][string[]]$Argumentos, [int]$SegundosLimite = 300)
    if (-not (Test-Path $Exe)) { throw "Não achei o programa: $Exe" }
    $info = New-Object Diagnostics.ProcessStartInfo
    $info.FileName = $Exe
    $info.Arguments = ($Argumentos | ForEach-Object { if ($_ -match '\s') { "`"$_`"" } else { $_ } }) -join ' '
    $info.UseShellExecute = $false
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    $info.CreateNoWindow = $true
    $p = [Diagnostics.Process]::Start($info)
    $saida = $p.StandardOutput.ReadToEndAsync()
    $erro = $p.StandardError.ReadToEndAsync()
    if (-not $p.WaitForExit($SegundosLimite * 1000)) {
        try { $p.Kill() } catch {}
        throw "O programa não respondeu em $SegundosLimite s ($([IO.Path]::GetFileName($Exe)) $($info.Arguments))."
    }
    $p.WaitForExit() # garante que a leitura da saída terminou
    return [pscustomobject]@{ Codigo = $p.ExitCode; Texto = ($saida.Result + $erro.Result).Trim() }
}

function Invoke-Adb {
    param([Parameter(Mandatory)][string[]]$Argumentos, [int]$SegundosLimite = 300)
    return Invoke-Programa -Exe $AdbExe -Argumentos $Argumentos -SegundosLimite $SegundosLimite
}

# Identificador do app gravado dentro de um APK (lido com o aapt2 que vem com o Unity).
function Get-PacoteDoApk([string]$CaminhoApk) {
    $pasta = Join-Path (Split-Path -Parent (Split-Path -Parent $AdbExe)) 'build-tools'
    $aapt2 = Get-ChildItem $pasta -Directory | Sort-Object { [version]($_.Name -replace '[^\d.]', '') } |
        Select-Object -Last 1 | ForEach-Object { Join-Path $_.FullName 'aapt2.exe' }
    if (-not $aapt2 -or -not (Test-Path $aapt2)) { throw "Não achei o aapt2 do Unity em: $pasta" }
    $r = Invoke-Programa -Exe $aapt2 -Argumentos @('dump', 'packagename', $CaminhoApk) -SegundosLimite 60
    $pacote = $r.Texto.Trim()
    if ($r.Codigo -ne 0 -or $pacote -notmatch '^[A-Za-z][\w]*(\.[A-Za-z][\w]*)+$') {
        throw "Não consegui ler o identificador de dentro do APK: $($r.Texto)"
    }
    return $pacote
}

# Liga o servidor do adb (ele continua rodando sozinho depois). Usa o "shell" do Windows de
# propósito: assim o servidor NÃO herda as saídas deste script. Se herdasse, quem lê a saída
# do script (um "| Select-Object", outro programa) ficaria esperando para sempre.
function Start-AdbServidor {
    if (-not (Test-Path $AdbExe)) { throw "Não achei o adb do Unity em: $AdbExe" }
    $info = New-Object Diagnostics.ProcessStartInfo
    $info.FileName = $AdbExe
    $info.Arguments = 'start-server'
    $info.UseShellExecute = $true
    $info.WindowStyle = [Diagnostics.ProcessWindowStyle]::Hidden
    $p = [Diagnostics.Process]::Start($info)
    if (-not $p.WaitForExit(60000)) { throw 'O adb não conseguiu iniciar em 60 s.' }
    if ($p.ExitCode -ne 0) { throw "O adb não conseguiu iniciar (código $($p.ExitCode))." }
}

# Lista os aparelhos que o adb enxerga: Serial, Estado (device / unauthorized / offline...) e Modelo.
function Get-Celulares {
    Start-AdbServidor
    $r = Invoke-Adb @('devices', '-l')
    if ($r.Codigo -ne 0) { throw "O adb não conseguiu listar os aparelhos: $($r.Texto)" }
    $lista = New-Object System.Collections.Generic.List[object]
    foreach ($linha in ($r.Texto -split "`r?`n")) {
        $m = [regex]::Match($linha.Trim(), '^(?<serial>\S+)\s+(?<estado>device|unauthorized|offline|no permissions|recovery|sideload|bootloader)\b(?<resto>.*)$')
        if (-not $m.Success) { continue }
        $modelo = [regex]::Match($m.Groups['resto'].Value, 'model:(\S+)').Groups[1].Value
        $lista.Add([pscustomobject]@{ Serial = $m.Groups['serial'].Value; Estado = $m.Groups['estado'].Value; Modelo = $modelo })
    }
    return $lista.ToArray()
}

# Identificador do app no Android (ex.: br.jogo.jangada), lido do ProjectSettings.asset.
function Get-PacoteAndroid {
    $arquivo = Join-Path $Projeto 'ProjectSettings\ProjectSettings.asset'
    $linhas = Get-Content $arquivo -Encoding UTF8
    for ($i = 0; $i -lt $linhas.Length; $i++) {
        if ($linhas[$i] -match '^\s*applicationIdentifier:\s*$') {
            for ($j = $i + 1; $j -lt [Math]::Min($linhas.Length, $i + 12); $j++) {
                $m = [regex]::Match($linhas[$j], '^\s+Android:\s*(\S+)\s*$')
                if ($m.Success) { return $m.Groups[1].Value }
            }
        }
    }
    throw 'Não achei o identificador do app Android no ProjectSettings.asset.'
}

# Escolhe o celular a usar. Devolve o serial ou explica o que fazer e devolve $null.
function Select-Celular([string]$SerialPedido) {
    $todos = @(Get-Celulares)
    if ($SerialPedido) { $todos = @($todos | Where-Object { $_.Serial -eq $SerialPedido }) }
    $prontos = @($todos | Where-Object { $_.Estado -eq 'device' })

    if ($prontos.Count -eq 1) { return $prontos[0].Serial }
    if ($prontos.Count -gt 1) {
        Write-Host 'Há mais de um aparelho conectado. Rode de novo escolhendo um com -Serial:' -ForegroundColor Yellow
        $prontos | ForEach-Object { Write-Host "  -Serial $($_.Serial)   ($($_.Modelo))" }
        return $null
    }
    if (@($todos | Where-Object { $_.Estado -eq 'unauthorized' }).Count -gt 0) {
        Write-Host 'O celular está conectado, mas ainda não autorizou este computador.' -ForegroundColor Yellow
        Write-Host '  Desbloqueie a tela do celular. Deve aparecer "Permitir depuração USB?".'
        Write-Host '  Marque "Sempre permitir neste computador" e toque em "Permitir". Depois rode de novo.'
        return $null
    }
    if (@($todos | Where-Object { $_.Estado -eq 'offline' }).Count -gt 0) {
        Write-Host 'O celular aparece como "offline". Tire o cabo, coloque de novo e rode de novo.' -ForegroundColor Yellow
        return $null
    }
    Write-Host 'Nenhum celular encontrado.' -ForegroundColor Yellow
    Write-Host '  1. Confira se o cabo é de dados (alguns cabos só carregam) e se está bem encaixado.'
    Write-Host '  2. No celular: Configurações > Opções do desenvolvedor > Depuração USB ligada.'
    Write-Host '  3. No S24 FE: Configurações > Segurança e privacidade > Proteção automática (Auto Blocker)'
    Write-Host '     precisa estar DESLIGADA, senão ela bloqueia os comandos pelo cabo USB.'
    return $null
}

# Explica em português as falhas conhecidas do Unity (ou $null se não reconhecer).
function Get-DicaFalhaUnity([int]$codigo, [string[]]$linhas) {
    $texto = ($linhas -join "`n")
    if ($codigo -eq 198 -or $texto.Contains('No valid Unity Editor license found')) {
        return 'O Unity não achou a licença. O Unity Hub deste PC é um app empacotado e guarda a licença numa pasta só dele: abra o Unity Hub (pode deixar minimizado) e rode de novo.'
    }
    if ($texto.Contains('another Unity instance is running with this project open') -or $texto.Contains('It looks like another Unity instance is running')) {
        return 'Outro Unity está com este projeto aberto. Feche o editor e rode de novo.'
    }
    return $null
}

# Mostra as últimas linhas de um log (sem quebrar se o log não abrir).
function Write-FimDoLog([string[]]$linhas, [int]$quantidade = 30) {
    if (-not $linhas -or $linhas.Length -eq 0) { return }
    $linhas | Select-Object -Last $quantidade | ForEach-Object { Write-Host "  $($_.TrimEnd())" }
}
