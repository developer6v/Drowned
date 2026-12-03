# Correções de 02/12/2026

Registro do que foi corrigido na sessão de 02/12/2026: o que o jogador via, o que mudou no código e como foi conferido.

| Issue | Assunto | PR |
|---|---|---|
| [SCRUM-201](https://drowned-cg.atlassian.net/browse/SCRUM-201) | Painéis de Pesquisa e Especialistas com linhas sobrepostas | #41 |
| [SCRUM-202](https://drowned-cg.atlassian.net/browse/SCRUM-202) | Tutorial aparece em toda partida nova | #42 |
| [SCRUM-203](https://drowned-cg.atlassian.net/browse/SCRUM-203) | 23 correções da busca de bugs | #43 |
| [SCRUM-204](https://drowned-cg.atlassian.net/browse/SCRUM-204) | Ícones de ajuda "?" na HUD | #44 |
| [SCRUM-205](https://drowned-cg.atlassian.net/browse/SCRUM-205) | Introdução em toda partida nova | #45 |
| [SCRUM-206](https://drowned-cg.atlassian.net/browse/SCRUM-206) | Música de fundo de teste | #46 |
| [SCRUM-207](https://drowned-cg.atlassian.net/browse/SCRUM-207) | Pesquisa: progresso por tecnologia e painel mais claro | #47 |

## Como foi conferido

- **EditMode:** 195/195 (três testes novos: reserva da obra, desligar a obra, ordem de desenho de pegadas grandes).
- **PlayMode:** teste de fumaça 3/3.
- **Prints em 1920x1080** (`HudScreenshotTests` 5/5 e `TutorialScreenshotTests` 2/2): painel de Pesquisa, painel de Especialistas, painel do Monumento e os passos do tutorial foram olhados um a um.
- **Build Windows** refeita com tudo.

**O que não foi conferido jogando.** Os testes em batch não simulam mouse e teclado. As correções de entrada (itens 2, 7, 8, 9, 10, 11, 12, 13, 15 e 21 abaixo) foram conferidas por leitura do código e compilação, não com alguém jogando. Vale passar por elas uma vez na build.

## SCRUM-201: linhas sobrepostas nos painéis

**O que se via:** em Pesquisa e Especialistas, ícone, título, descrição e botão de uma linha invadiam a linha de baixo.

**Causa:** cada linha era um painel com o layout horizontal num filho esticado. A altura preferida da linha vinha só da imagem de fundo (cerca de 22 px), não do conteúdo.

**Correção:** `UiKit.RowPanel` põe o layout horizontal no próprio painel, então a altura vem do conteúdo. Usado em `ResearchPanelView`, `SpecialistPanelView` e `ToastView` (os avisos rápidos tinham o mesmo defeito). Dois prints novos em `HudScreenshotTests`: `pesquisa.png` e `painel-especialistas.png`.

## SCRUM-202: tutorial em toda partida nova

**Decisão de 02/12:** o tutorial aparece sempre que um jogo novo começa, não só na primeira vez.

**Correção:** saiu a gravação de "tutorial feito" em PlayerPrefs (`TutorialView`) e o botão "Rever tutorial" das Opções (`MainMenuView`), que perdeu a função. Continua podendo ser pulado e não aparece em partida carregada de um save.

## SCRUM-203: busca de bugs

A busca foi feita por leitura do código em três frentes (sistemas e save, interface, mundo e câmera). A numeração é a da issue.

### Jogabilidade

**1. A obra do Monumento zerava o estoque e causava colapso.**
Com a obra ligada, ela tirava do estoque até zero a cada tick, e a barra do topo continuava mostrando saldo positivo, porque a obra não entrava na conta do "/dia".
- A obra agora só usa o que passa de uma **reserva**: N dias do consumo atual da cidade. N é `monumentReserveDays` em `docs/balanceamento/Tempo.csv` (valor inicial 1; 0 volta ao comportamento antigo).
- O "/dia" da barra do topo desconta o que a obra está levando (`MonumentManager.DrainPerDay`).
- Quando a obra está ligada e parada por causa da reserva, o painel do Monumento diz isso.
- Arquivos: `MonumentManager`, `GameRules`, `GameManager`, `BalanceSheetImporter`, `ResourceBarView`, `MonumentPanelView`, `Tempo.csv`, `GameRules.asset`.

**2. Espaço e 1/2/3 despausavam o jogo com o menu de pausa aberto.**
O menu de pausa desabilita os atalhos de velocidade enquanto está aberto, e os atalhos não fazem nada depois que a partida acaba. Arquivos: `PauseMenuView`, `GameSpeedInput`.

**3. Monumento voltava a ser ruína depois de carregar um save.**
O sprite só era atualizado ao concluir uma etapa. Agora também é atualizado quando o save é aplicado. Arquivo: `MonumentBehaviour`.

**4. Pesquisa sem Laboratório não avisava nada.**
Dava para iniciar uma pesquisa com 0 pontos/dia e a barra nunca andava. O cabeçalho do painel agora mostra, em âmbar, "Sem Laboratório: construa um para gerar pontos de pesquisa". Continua valendo uma pesquisa por vez. Arquivo: `ResearchPanelView`.

**5. Botão "Melhorar" ficava desatualizado.**
O painel da estrutura selecionada só era recalculado ao selecionar. Agora acompanha estoque, pesquisa concluída e especialista novo. Arquivo: `BuildBarView`.

**6. Um travamento virava dias simulados.**
O relógio recebia o tempo real do quadro sem limite. Agora há um teto de 0,25 s por quadro (`GameClockBehaviour.MaxFrameSeconds`).

### Controles e painéis

**7. Rolar a lista de Pesquisa dava zoom no mapa.**
A câmera ignora a roda do mouse e não começa um arrasto quando o ponteiro está sobre a UI. Arquivo: `CameraController2D`.

**8. Pesquisa e Especialistas abriam um sobre o outro; Esc não fechava.**
Abrir um fecha o outro, e Esc fecha o painel aberto antes de pensar em abrir o menu de pausa. Arquivos: `HudBuilder`, `PauseMenuView`.

**9. Esc cancelava a construção e abria o menu de pausa junto.**
Dependia da ordem em que o Unity rodava os scripts. O menu de pausa agora roda antes (`DefaultExecutionOrder(-10)`), vê a construção ainda ativa e deixa o Esc para ela.

**10. Arrastar o mapa com o botão direito cancelava a construção.**
O cancelamento passou a ser no **soltar** do botão direito sem ter arrastado (até 8 px). Arrastar move o mapa e mantém a construção. Arquivos: `GameInput.RightClickCancel`, `BuildModeController`, `StructureSelector`.

**11. Enter durante a introdução empilhava outra introdução.**
A navegação da UI por teclado foi desligada (a interface é só de mouse), e a introdução não aceita uma segunda cópia enquanto uma está na tela. Arquivos: `UiKit.EnsureEventSystem`, `IntroView`.

**12. Clicar no corpo de um prédio selecionava a célula de trás.**
A seleção agora testa primeiro o corpo desenhado do prédio (pela malha justa do sprite) e escolhe o que está por cima; o losango do chão continua valendo como segunda opção. Arquivo: `StructureSelector`.

**13. Fantasma de estruturas 2x2 deslocado do cursor.**
A conta em células inteiras deixava o cursor no canto da Fazenda e do Laboratório. O cursor agora fica no centro da pegada. Arquivo: `BuildModeController`.

**14. Painel do Monumento não comportava o texto "Falta: ...".**
O painel tinha 230 px fixos. Agora cresce com o conteúdo (`UiKit.ColumnPanel`).

**15. Tutorial desfazia a pausa do jogador; "Clique na Moradia" podia pedir dois cliques.**
Depois que o jogador solta o tempo, a pausa é dele e o fim do tutorial não mexe nela. Ao entrar no passo da Moradia com uma estrutura já escolhida na barra, a escolha é limpa para o clique pedido contar. Arquivo: `TutorialView`.

### Menores

**16. Alarme de crise tocava duas vezes.** Só o `AudioManager` toca; saiu a segunda chamada em `CrisisAlertView`.

**17. "3 dias até o colapso" podia virar 2 dias e pouco.** A regra não mudou: a contagem fecha nas viradas de dia. O que mudou foi o texto do alerta, que agora diz o dia exato: "Colapso no fim do dia N se nada mudar". Arquivo: `CrisisAlertView`.

**18. Tela final contava as 4 estruturas iniciais como construídas.** As iniciais são descontadas (`GameStats.ExcludeFromBuilt`).

**19. "Guardados" não atualizava com o painel de Pesquisa aberto.** Evento novo `ResearchManager.OnStoredPointsChanged`.

**20. Monumento e estruturas 2x2 cobriam o que estava na frente.** A ordem de desenho de pegadas maiores que 1x1 usa a profundidade da âncora + (lado - 1), não só a âncora (`StructureManagerBehaviour.SortingOrderFor` com largura e altura). Dois objetos que não se tocam ainda podem empatar; não vi caso em que isso apareça.

**21. Gerador selecionado não mostrava o destaque.** A animação de brilho repintava o sprite todo quadro. O destaque passa pelo animador (`StructureAnimator.SetTint`) e o brilho multiplica por ele.

**22. Mergulhador podia nascer dentro do Monumento e ficar preso.** O último recurso do sorteio era o centro do mapa, que fica dentro do Monumento. Agora é a célula andável mais próxima do centro. Arquivo: `InhabitantWalkers`.

**23. Cosméticos.** As bolhas da montagem nascem antes de o sprite ser achatado, então saem do topo (`StructureAnimator`). No botão de construção selecionado, o custo usa a cor escura do texto sobre âmbar (`BuildBarView`).

## SCRUM-204: ícones de ajuda "?"

**Pedido de 02/12:** um ícone de dúvida em alguns pontos da tela, para quando o jogador não souber o que fazer.

Passar o mouse sobre o "?" abre um balão com uma explicação curta; tirar o mouse fecha. O balão abre para baixo ou para cima conforme o espaço, não sai da tela e não bloqueia cliques.

| Onde | O que explica |
|---|---|
| Barra de recursos | estoque e taxa por dia, colapso, fome, como subir a taxa |
| Botões de velocidade | pausa, 1x/2x/3x e os atalhos de teclado |
| Painel de População | habitantes e vagas, quando a população cresce, para que serve |
| Painel do Monumento | objetivo do jogo, ligar a obra, reserva, requisitos das etapas |
| Barra de construção | como construir e cancelar, letras do custo, melhorar/remover, câmera |
| Painel de Pesquisa | de onde vêm os pontos, uma tecnologia por vez, "Bloqueada" |
| Painel de Especialistas | como chegam e o que fazem |

**Para pôr em outro lugar:** `HelpHint.Create(pai, "texto")` dentro de um layout, ou `HelpHint.CreateAtCorner(painel, "texto")` no canto superior direito de um painel. Os textos ficam no próprio view que cria o ícone; quando citam um número de regra (dias até o colapso, etapas do Monumento), leem das regras.

**Conferido:** `HudScreenshotTests.Print_da_ajuda` conta os sete ícones, exige texto em todos e gera `ajuda-icones.png` e `ajuda-balao.png`. O abrir ao passar o mouse não foi testado jogando.

No mesmo PR, os botões da barra de construção passaram de 190 para 206 px de largura: "Fazenda de algas" e "Planta de oxigenio" quebravam em duas linhas.

## SCRUM-205: introdução em toda partida nova

A introdução em 5 quadros só tocava na primeira vez que se clicava em "Jogar". Saiu a gravação de "introdução vista" em PlayerPrefs (`IntroView`): agora "Jogar" sempre conta a história antes de entrar na partida. Continua podendo ser pulada, e "Continuar" (save) não toca a introdução.

## SCRUM-206: música de fundo de teste

- **Música:** `Assets/Audio/Resources/Final/music_loop.ogg`, 64 s em loop, calma, em Lá menor (pad de acordes, baixo e uma melodia de "sino" com eco). É gerada por síntese em `tools/audio/make_music.py`, sem arquivo de terceiros; para mudar a música, edite o script (acordes em `CHORDS`, melodia em `MELODY`) e rode `python -I tools/audio/make_music.py`.
- **Onde toca:** no menu, na introdução e durante a partida. O `AudioManager` ganhou um canal de música, e o menu principal passou a criar o `AudioManager` (antes só a cena de jogo tinha som).
- **Volume:** o controle "Ambiente" das Opções virou "Música" e vale para os dois; o ambiente fica mais baixo que a música.
- **Limite:** a música recomeça do início ao passar do menu para a partida, porque cada cena cria o seu `AudioManager`.
- **Conferido:** duração, canais e ausência de salto na emenda do loop foram medidos pelo script. Ninguém ouviu ainda: se agrada, é teste de ouvido.

## SCRUM-207: pesquisa que não anda e pesquisa que "some"

**Relato jogando a build:** "clico em pesquisar e a barra de progresso não progride e quando eu clico em outro, a anterior simplesmente some". O aviso no topo do painel (item 4 da SCRUM-203) não bastou.

Havia três situações por trás disso:

| Situação | Antes | Agora |
|---|---|---|
| Sem Laboratório | o clique era aceito e a barra ficava parada | o botão fica desabilitado com "Sem laboratório", e o topo diz onde construir |
| Tempo pausado (o tutorial começa pausado) | a barra ficava parada sem explicação | o topo avisa que a pesquisa só avança com o tempo andando |
| Trocar de tecnologia | os pontos da anterior iam para "Guardados" e entravam na nova; a barra dela zerava | cada tecnologia guarda o próprio progresso: a barra fica onde parou e o botão vira "Continuar" |

Também mudou:
- A linha com progresso mostra os pontos ("10 / 50 pts") e, na que está em andamento, a previsão em dias.
- A barra de progresso ficou mais alta e em âmbar.
- O botão da tecnologia em andamento passou de "Cancelar" para "Pausar", que é o que ele faz agora.
- Continua valendo uma tecnologia em andamento por vez.

**Código:** `ResearchManager` guarda os pontos por tecnologia (`PointsIn`, `ProgressOf`, `InvestedPoints`, `DaysToFinishCurrent`); `Cancel()` passou a pausar sem devolver os pontos ao banco. O save ganhou a lista `research.progress`; saves antigos, que só tinham a tecnologia atual, continuam carregando. Painel em `ResearchPanelView`.

**Conferido:** três testes novos em `ResearchManagerTests` (pausar, trocar, restaurar) e dois prints: `pesquisa.png` (sem Laboratório) e `pesquisa-andamento.png` (uma pausada, outra em andamento).

## O que ficou de fora

- **Sombra achatada na animação de montagem:** a sombra é filha do sprite e acompanha a escala. É rápido e pouco visível; não mexi.
- **Mergulhador sem rota recalcula todo quadro:** com a correção do item 22 o caso deixa de acontecer pelo caminho conhecido; a repetição em si continua no código.
- **Regra do colapso (item 17):** se o grupo preferir contar dias inteiros zerados em vez de viradas de dia, é mudança de regra em `CollapseMonitor` e nos testes dele.
- **Saves antigos:** partidas salvas antes de hoje guardam o contador de estruturas construídas já com as 4 iniciais somadas.

## Para quem balanceia

Há uma chave nova em `docs/balanceamento/Tempo.csv`:

| Chave | Valor | Significado |
|---|---|---|
| `monumentReserveDays` | 1 | dias de consumo da cidade que a obra do Monumento deixa no estoque |

Com reserva 1 a obra anda mais devagar em cidades que produzem pouco acima do que consomem. Se a restauração ficar lenta demais nos testes de jogo, baixar para 0.5 antes de mexer nos custos das etapas.
