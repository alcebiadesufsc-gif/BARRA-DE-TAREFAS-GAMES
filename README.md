# GlassCarousel

Launcher de jogos e aplicativos para **Windows 11**: uma barra de vidro fosco no topo da tela, com ícones grandes
em carrossel horizontal (inspirada no Dock do macOS e nos catálogos da Netflix). Independente da barra de tarefas
do Windows, que não é alterada de forma alguma.

**C# · WPF · .NET 10 · sem NuGet de terceiros · 100% offline**

> ⚠️ **Estado desta entrega:** o código-fonte, o script de instalador e o pipeline de build estão completos,
> mas **o projeto ainda não foi compilado nem executado** — foi escrito em um ambiente Linux sem .NET SDK e sem
> acesso ao NuGet. Por isso **não há `.exe` nem instalador pré-compilados neste pacote**. Siga a seção
> "Como gerar o executável e o instalador" (leva alguns minutos). Se aparecer qualquer erro de compilação ou
> comportamento diferente do descrito, é um bug a corrigir — envie a mensagem de erro.

## Como gerar o executável e o instalador

### Opção A — No seu PC com Windows 11
```powershell
winget install Microsoft.DotNet.SDK.10
winget install JRSoftware.InnoSetup
cd GlassCarousel
.\build.ps1
```
Resultado:
- `publish\win-x64\GlassCarousel.exe` — executável (pasta completa, versão portátil)
- `dist\GlassCarousel-Setup-1.0.0.exe` — **instalador**

Parâmetros: `-FrameworkDependent` (menor; exige o .NET 10 Desktop Runtime), `-Runtime win-arm64`, `-SkipInstaller`, `-Version 1.2.0`.
Por padrão o build é *self-contained*: o usuário final **não precisa instalar o .NET**.

### Opção B — Sem instalar nada (GitHub Actions)
Suba esta pasta para um repositório no GitHub e rode o workflow **Build GlassCarousel** (aba *Actions*).
Ao terminar, baixe os artefatos `GlassCarousel-Instalador` e `GlassCarousel-Portatil-win-x64`.

### Instalador
Criado com Inno Setup 6: instala para o usuário atual (sem pedir administrador), cria atalho no **menu Iniciar**,
atalho opcional na área de trabalho, opção "iniciar com o Windows", e é desinstalável em
*Configurações → Aplicativos* (pergunta se deseja apagar também suas configurações). O instalador não é assinado
digitalmente, então o SmartScreen pode exibir um aviso na primeira execução.

## Como usar
1. Ao abrir pela primeira vez, a janela de **Configurações** aparece. O app continua rodando na **bandeja do sistema**
   (ícone perto do relógio); clique duas vezes nele, ou abra o atalho de novo, para reabrir as configurações.
2. Na barra, clique em **+**, escolha o `.exe` do jogo. O ícone original é extraído automaticamente; confirme/edite o nome.
   Se o executável não tiver ícone, você escolhe uma imagem PNG, JPG ou ICO.
3. **Clique em um ícone** para abrir o jogo. **Botão direito**: editar nome/ícone, abrir a pasta do arquivo, remover.
4. **Reordenar:** arraste e solte os ícones na barra (arraste sobre uma seta para mudar de página no meio do gesto)
   ou use a aba *Biblioteca* nas configurações (arrastar, ou Mover para cima/baixo).
5. **Navegar:** setas, roda do mouse ou pontos indicadores de página.
6. Tudo é salvo automaticamente em `%AppData%\GlassCarousel\` (`config.json` + pasta `icons`). Nenhuma edição manual é necessária.

## Configurações disponíveis
| Aba | Opções |
|---|---|
| Aparência | opacidade do fundo, tamanho dos ícones (48–128), ícones por página (3–12), animações liga/desliga |
| Posição | topo centralizado / esquerda / direita, distância do topo, monitor (principal, onde está o mouse, ou um específico) |
| Comportamento | exibir só com a área de trabalho em primeiro plano (liga/desliga), iniciar com o Windows |
| Biblioteca | adicionar, editar, remover, reordenar |

Menu da bandeja: Configurações, Adicionar jogo, Ocultar barra (pausa), Sair.

## Como funciona (e limitações conhecidas)
- **Vidro fosco:** usa o acrílico nativo do DWM (`DWMWA_SYSTEMBACKDROP_TYPE`), disponível a partir do Windows 11 **22H2
  (build 22621)**. O raio dos cantos e a sombra são os do sistema (cantos de ~8 px, não configuráveis). Em versões
  mais antigas o app funciona, mas com fundo escuro opaco em vez de vidro.
- **Não rouba o foco:** a janela usa `WS_EX_NOACTIVATE` e responde `MA_NOACTIVATE` a cliques; não aparece na barra
  de tarefas nem no Alt+Tab.
- **"Área de trabalho em primeiro plano":** é uma *heurística* — a cada 250 ms o app verifica a classe da janela em foco
  (`Progman`, `WorkerW`, barra de tarefas e bandeja = área de trabalho). Janelas do próprio GlassCarousel mantêm a barra
  visível. Menu Iniciar, busca e Alt+Tab contam como "outro aplicativo" e ocultam a barra. Se uma versão futura do
  Windows mudar esses nomes de classe, desative a opção "somente na área de trabalho".
- **Com a opção desligada**, a barra fica sempre por cima, inclusive sobre jogos em tela cheia.
- **Programas que exigem administrador:** aparece o pedido de elevação (UAC) normal do Windows.
- **Somente `.exe`** (não aceita `.lnk`, `.url` nem protocolos como `steam://`). Para jogos de Steam/Epic/GOG, adicione o `.exe` do jogo.
- **Ícone:** extraído até 256×256 quando o executável possui essa resolução; ícones só pequenos ficam menos nítidos.
- **Vários monitores:** posicionamento em pixels físicos com DPI por monitor; se o monitor salvo for desconectado, usa o principal.
- **Instância única:** abrir o app de novo apenas abre as configurações da instância em execução.
- **Logs de erro:** `%AppData%\GlassCarousel\log.txt`.

## Estrutura
```
GlassCarousel/
├─ build.ps1                       Publica o app e gera o instalador
├─ installer/GlassCarousel.iss     Script do instalador (Inno Setup)
├─ .github/workflows/build.yml     Build automático no GitHub
└─ src/GlassCarousel/
   ├─ App.xaml(.cs)                Instância única, bandeja, ciclo de vida
   ├─ Models/                      GameEntry, AppSettings, ConfigFile
   ├─ Services/                    Persistência, ícones, biblioteca, início com Windows, detecção de foco
   ├─ Native/NativeMethods.cs      Win32/DWM (P/Invoke)
   ├─ Views/                       Barra (CarouselWindow), Configurações, Editar item
   └─ Assets/GlassCarousel.ico     Ícone do aplicativo
```
