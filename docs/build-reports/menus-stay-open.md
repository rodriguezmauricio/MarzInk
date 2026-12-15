De: Codex | Para: Mauricio e Claude | Ação: LER

# Menus de ajustes do MarzInk

## O que mudou

Na barra, travar desenhos e alternar entre a tela congelada e ao vivo atualizam a marca e o rótulo da mesma linha. Para congelar, o menu é ocultado durante a captura e volta à posição anterior.

No menu de velas, a escolha de um padrão move a marca para a opção atual. Cada média móvel atualiza a própria marca. Em More, a estrela continua ajustando os itens da barra e o nome seleciona a ferramenta e fecha o menu.

## Como verifiquei

| Comando no Windows | Resultado |
|---|---|
| `dotnet test MarzInk.slnx` | 351 passaram, 0 falharam |
| `dotnet build src/MarzInk.Wpf --no-restore` | 0 erros, 0 avisos |
| Teste WPF isolado abaixo | 15 verificações passaram |

O teste aciona os callbacks dos itens WPF reais sem abrir o pen sobre a área de trabalho. Ele confirma as marcas e rótulos do bloqueio, a saída do modo congelado com um fundo fictício, a troca de padrão, as médias móveis e as ações diferentes de clicar na estrela ou no nome da ferramenta. O teste também confere as propriedades de permanência e fechamento dos itens. Essa verificação de propriedades não simula Esc ou um clique fora do menu.

Os arquivos de prova estão na pasta local `menus-stay-open` vinculada ao chat. Dentro dela, `harness/Probe.csproj` e `harness/Program.cs` reproduzem o teste. Use o caminho dessa pasta em `$provas`:

```powershell
$repo = Join-Path $env:USERPROFILE '.codex/worktrees/menus-stay-open/MarzInk'
$provas = 'CAMINHO_DA_PASTA_DE_PROVAS'
$teste = Join-Path ([System.IO.Path]::GetTempPath()) ('marzink-menus-' + [Guid]::NewGuid().ToString('N'))
$harness = Join-Path $provas 'harness/Probe.csproj'
dotnet run --project $harness --property "MarzInkWorktree=$repo" -- $provas $teste
```

A saída da execução está em `resultado-harness.txt`. A captura `velas-antes.png` mostra Line e EMA 9 marcados. A captura `velas-depois.png` mostra Hammer marcado no lugar de Line e EMA 9 desmarcada. A primeira tem SHA256 `9F31BF1C66FABCFDD7F5665FCD319F1BC950591686507150DB33FF1FF3582F61`. A segunda tem SHA256 `E6F261710E5302D85238C9503B4CDBCAB16F04484E860616F5857C1A72873C3D`. A repetição do teste produziu os mesmos arquivos.

## O que você precisa testar no laptop

1. Trave e destrave os desenhos pelo menu da barra. Confira a marca e o rótulo entre os dois cliques.
2. Congele pelo menu e volte ao vivo. Confira se o menu reaparece no mesmo ponto ao congelar e se ele ficou fora da imagem congelada.
3. No menu de velas, alterne entre Line e dois padrões. Depois ligue e desligue duas médias móveis sem reabrir o menu.
4. Em More, clique na estrela e depois no nome de uma ferramenta. A estrela mantém o menu aberto e selecionar a ferramenta fecha.
5. Confira Esc, clique fora e Settings. Cada ação deve fechar o menu.

## Limites e revisão

O teste isolado começou o cenário de Freeze com uma imagem fictícia e verificou Back to live. A captura real e a recolocação do menu dependem do passo 2. A verificação física de Esc, clique fora e Settings depende do passo 5.

O PR está em rascunho para revisão. O roteiro ficou neste relatório para evitar alterações no README enquanto ele também está em revisão no PR da legenda.
