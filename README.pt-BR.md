# Pause on Disconnect

[![CI](https://github.com/Pedro-Benitah/pause-on-disconnect/actions/workflows/ci.yml/badge.svg)](https://github.com/Pedro-Benitah/pause-on-disconnect/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/Pedro-Benitah/pause-on-disconnect)](https://github.com/Pedro-Benitah/pause-on-disconnect/releases)
[![Licença: MIT](https://img.shields.io/badge/licen%C3%A7a-MIT-blue.svg)](LICENSE)

**English:** [README.md](README.md)

A bateria do fone Bluetooth acaba e o Spotify continua tocando, agora pelo alto-falante do notebook.
O Pause on Disconnect é um programa pequeno de bandeja para Windows que pausa a mídia no instante em
que a saída de áudio **em uso** some, e não mexe em mais nada.

![Menu da bandeja e o aviso mostrado depois de uma pausa](assets/menu.svg)

## O que ele faz

| Situação | Resultado |
| --- | --- |
| Fone Bluetooth desligado, fora de alcance ou sem bateria | **pausa** |
| Headset USB desconectado, dock removida, saída Wi-Fi/HDMI perdida durante o uso | **pausa** |
| O PC volta da suspensão e o fone usado antes de dormir não está mais lá | **pausa** |
| Você troca a saída à mão (o aparelho anterior continua conectado) | continua tocando |
| Some uma saída que não estava em uso (o áudio HDMI de um monitor que dormiu) | continua tocando |
| Microfones, ou aparelho desativado no painel de Som | ignorado |
| Microsoft Teams (chamadas, reuniões, toque) | **nunca é tocado** |

Pausa o Spotify, o YouTube e outros sites no Chrome, Edge ou Firefox, e qualquer app que apareça no
controle de mídia do Windows. Se você quiser, ele retoma o que pausou quando o mesmo aparelho volta
em até 15 segundos.

## Instalação

1. Baixe `PauseOnDisconnect-<versão>.zip` em [Releases](https://github.com/Pedro-Benitah/pause-on-disconnect/releases)
   e confira com o `SHA256SUMS.txt`:
   ```powershell
   Get-FileHash .\PauseOnDisconnect-1.0.0.zip -Algorithm SHA256
   gh attestation verify .\PauseOnDisconnect-1.0.0.zip -R Pedro-Benitah/pause-on-disconnect   # opcional
   ```
2. Extraia e rode, no PowerShell:
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\install.ps1
   ```

O instalador não pede administrador. Ele copia o programa para
`%LOCALAPPDATA%\Programs\PauseOnDisconnect`, cria um atalho na área de trabalho e registra uma tarefa
agendada do seu usuário, que o inicia **no logon e sempre que o PC acorda** (suspensão, Modern Standby
ou hibernação). A tarefa nunca abre uma segunda cópia.

O executável não tem assinatura digital, então o SmartScreen pode avisar na primeira execução ("Mais
informações" → "Executar assim mesmo"). Se preferir, compile você mesmo: leva segundos e só precisa
do Windows.

**Remover:** `.\uninstall.ps1` (com `-RemoveSettings` apaga também configurações e logs).

## Uso

Clique no ícone de fone na bandeja para ver a saída em uso. Com o botão direito abre o menu: ligar ou
desligar o monitor, retomar ao reconectar, avisos, iniciar com o Windows, pausar agora, configurações
e log. Abrir o atalho da área de trabalho com o programa rodando mostra o estado, sem abrir outra cópia.

As configurações ficam em `%LOCALAPPDATA%\PauseOnDisconnect\settings.json` e valem assim que o arquivo
é salvo. Valores inválidos vão para o log e são trocados pelos padrões.

| Chave | Padrão | Significado |
| --- | --- | --- |
| `enabled` | `true` | Monitor ligado ou desligado |
| `switchGraceSeconds` | `3` | Aparelho que deixou de ser padrão há tão pouco ainda conta como em uso |
| `pauseCooldownSeconds` | `2` | Uma rajada de eventos da mesma desconexão pausa uma vez só |
| `resumeOnReconnectSeconds` | `0` | Retoma o que pausou se o mesmo aparelho voltar a tempo (`0` = nunca) |
| `ignoredApps` | `["teams"]` | Apps que nunca são pausados, comparados sem diferenciar maiúsculas |
| `logDeviceNames` | `true` | `false` grava rótulos `device-1a2b` em vez do nome dos aparelhos |
| `showNotifications` | `true` | Avisa só quando algo foi realmente pausado |

Linha de comando: `PauseOnDisconnect.exe --list-sessions | --pause-now | --exit | --version | --help`.

## Como funciona

```mermaid
flowchart LR
    A[Core Audio<br/>IMMNotificationClient] -->|estado / padrão mudou| Q[(fila de eventos)]
    P[WM_POWERBROADCAST<br/>suspensão / retomada] --> Q
    Q --> W[thread de trabalho]
    W --> D{DisconnectPolicy<br/>lógica pura}
    D -->|Pausar| S[Controles de mídia do sistema<br/>TryPauseAsync por sessão]
    D -->|Nada| L[registra o motivo]
    S -.->|pula| T[Teams e apps ignorados]
```

- O Windows avisa mudanças de aparelho por callbacks do Core Audio. Eles só enfileiram, e uma única
  thread toma todas as decisões: a regra não precisa de trava e os objetos COM ficam num só apartment.
- A `DisconnectPolicy` sabe qual saída é a padrão para mídia e qual era há um instante. Se esse
  aparelho some, pausa. A troca manual não gera perda de aparelho, então nunca pausa.
- A pausa passa pelos controles de mídia do sistema, uma sessão por vez. A tecla global de
  play/pause nunca é enviada, porque é o Windows quem decide que app a recebe, e poderia ser uma chamada.
- Ao acordar, o programa se registra de novo no serviço de áudio e confere a saída usada antes de
  dormir, porque eventos podem se perder enquanto os apps ficam congelados no standby. Uma checagem por
  minuto reconecta se o serviço de áudio reiniciar.

As decisões de projeto e seus custos estão em [docs/adr](docs/adr).

## Limitações conhecidas

- Navegadores Chromium expõem uma única sessão de mídia para o navegador inteiro, que segue a aba
  ativa mais recente. Com várias abas tocando, só essa é pausada.
- Apps que não se integram aos controles de mídia do Windows não podem ser pausados (por exemplo, o VLC
  com essa opção desligada, ou páginas que tocam só por Web Audio).
- Fone com fio na entrada de 3,5 mm só é detectado se o driver de áudio avisar a remoção do plugue;
  em muitos notebooks ele é o mesmo aparelho "Alto-falantes".
- O Teams numa aba do navegador é a sessão do navegador e é tratado como qualquer site.

Mais em [docs/troubleshooting.md](docs/troubleshooting.md).

## Privacidade e segurança

Sem acesso à rede, sem telemetria, sem administrador. Escreve só na pasta de instalação e em
`%LOCALAPPDATA%\PauseOnDisconnect`. Veja [SECURITY.md](SECURITY.md).

## Desenvolvimento

Requisitos: Windows 10 1809 ou mais novo, com .NET Framework 4.8 (já vem no Windows). Sem SDK e sem
NuGet: o build usa o compilador C# que acompanha o Windows.

```powershell
.\build.ps1                    # compila com avisos como erro, roda os testes e testa o exe
.\scripts\install.ps1          # instala o build que você acabou de gerar
```

A lógica de decisão (`src/Core`) não depende do Windows e tem testes unitários que reproduzem
sequências de eventos. O que precisa de hardware de verdade está em [docs/manual-tests.md](docs/manual-tests.md).
Veja [CONTRIBUTING.md](CONTRIBUTING.md).

## Licença

[MIT](LICENSE)
