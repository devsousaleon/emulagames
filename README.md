<div align="center">
  <img src="src/presentation/renderer/assets/brand/controller.png" alt="" width="96">
  <h1>EmulaGames</h1>
  <p>Biblioteca local de jogos de PC, PlayStation 2, PlayStation 3 e Super Nintendo para Windows 10 e 11 (x64).</p>
</div>

![Tela inicial do EmulaGames com o último jogo, os jogados recentemente e as plataformas](docs/images/inicio.png)

## Recursos

- **Biblioteca única** com busca, filtro por plataforma, favoritos, ordenação e exibição em grade ou lista.
- **Sessão integrada**: o jogo abre dentro do EmulaGames, com modos de escala e tela cheia.
- **Estados salvos** com imagem e data, atalhos no controle e backup dos saves.
- **Continuar jogando** com o último jogo, o tempo jogado e os jogos recentes.
- **Modo TV** em tela cheia, para controle ou teclado.
- **Busca rápida** de jogos e ações com **Ctrl K**.
- **Diagnóstico das plataformas** em Configurações, com o que falta e como resolver.
- **Aparência** clara ou escura, com cinco cores.
- **Atualização automática** pelo GitHub Releases, com verificação do arquivo.

| Biblioteca | Modo TV |
| --- | --- |
| ![Biblioteca com jogos de todas as plataformas em grade](docs/images/biblioteca.png) | ![Modo TV com a prateleira de jogos recentes](docs/images/modo-tv.png) |
| **Configurações** | **Modo claro** |
| ![Configurações com aparência, atualização e diagnóstico das plataformas](docs/images/configuracoes.png) | ![Tela inicial no modo claro com a cor azul](docs/images/modo-claro.png) |

As imagens usam uma biblioteca de demonstração. Os emuladores acompanham o EmulaGames. Jogos, BIOS e firmware, não.

## Instalar

1. Baixe `EmulaGames-Setup.exe` em [Releases](https://github.com/devsousaleon/emulagames/releases/latest).
2. Abra o arquivo. O EmulaGames é instalado em `%LOCALAPPDATA%\Programs\EmulaGames`, sem pedir administrador, cria os atalhos na Área de Trabalho e no Menu Iniciar e abre em seguida.
3. Em **Configurações**, indique a BIOS do PS2 e as pastas de jogos. Para o PS3, instale também o firmware.

O programa não tem assinatura digital, e o Windows pode mostrar um aviso na primeira abertura.

Para remover, use **Configurações → Aplicativos** do Windows. Os jogos, os saves, os estados salvos e as configurações continuam guardados para uma nova instalação. Um atalho que você apagou não volta nas atualizações.

**Sem instalar:** `EmulaGames.exe` é o mesmo programa em um só arquivo, que extrai o que precisa a cada abertura. Guarde-o em uma pasta em que você possa gravar, para que as atualizações funcionem. **Configurações → Instalar no computador** faz a instalação a partir dele, com os mesmos dados. Depois disso, abrir esse arquivo leva à versão instalada, a menos que ela seja mais antiga.

O EmulaGames usa o Microsoft Edge WebView2, que já vem no Windows 11 e na maioria das instalações do Windows 10. Se ele faltar, o programa oferece a página de download da Microsoft.

## Plataformas

| Plataforma | Emulador | Formatos |
| --- | --- | --- |
| PlayStation 2 | PCSX2 (integrado) | `iso`, `chd`, `cso`, `zso`, `gz`, `bin`, `img`, `mdf`, `elf`, `dump` |
| PlayStation 3 | RPCS3 (integrado) | `iso`, `bin`, `elf`, `self` e pastas de disco com `PS3_GAME` |
| Super Nintendo | ares (integrado) | `sfc`, `smc`, `fig`, `swc`, `zip` |
| Windows | Nenhum | Executáveis `exe` |

## Emuladores e biblioteca

Os caminhos abaixo são os padrões. Todos podem ser trocados em **Configurações**.

- **PCSX2** 2.8.2 vem dentro do EmulaGames. No primeiro uso de cada versão, o EmulaGames extrai o programa em `emulators` e copia os cartões de memória e as configurações para `pcsx2-backup-<versão>`, no perfil do aplicativo. As configurações, os cartões de memória e os saves ficam na subpasta `pcsx2`. Para usar uma instalação própria, clique em **Usar outro** em **Configurações → Instalações e BIOS**. **Usar o integrado** desfaz a escolha. Jogos e BIOS abrem só com a imagem, sem os menus do PCSX2, e **Encerrar** fecha a sessão sem pedir confirmação: salve no jogo antes. **Abrir emulador** continua mostrando a interface completa, com as configurações.
- **Controles do PS2, do PS3 e do Super Nintendo** são escolhidos em **Configurações → Controles**, para dois jogadores. No PS2 e no Super Nintendo, cada jogador pode usar controle e teclado juntos. No PS3, cada um usa um controle ou o teclado: escolha **Controle** para os compatíveis com XInput e **DualSense** ou **DualShock 4** para os da PlayStation. O DualShock 3 precisa de um programa que o apresente como XInput. No PS2 e no PS3, a mesma tela ajusta a zona morta dos analógicos e a força da vibração. As demais opções, como macros, ficam em **Abrir emulador**. Para um jogo ter os próprios controles, abra os detalhes dele e clique em **Controles deste jogo**. **Usar os gerais** desfaz a escolha. No PS3, a tela altera o perfil global do RPCS3 e guarda o original ao lado dele, com o final `.emulagames-backup`. Perfis que você criou no RPCS3 para um jogo não mudam e têm prioridade.
- **Som, imagem e pausa** ficam em **Configurações → Som, imagem e pausa**: volume, som ao abrir, formato da imagem, sincronia vertical e pausa automática ao trocar para outro programa. A coluna **Todos** vale para os três consoles, e cada console pode ter um valor próprio. PS2 e PS3 também têm resolução interna, filtro de texturas, realce de nitidez e a opção de mostrar o FPS; resoluções maiores exigem mais da placa de vídeo. **Usar qualidade recomendada** ajusta as três primeiras para a altura da sua tela: em 1920 × 1080, 3× no PS2 e 1,5× no PS3. Se um jogo ficar lento, diminua a resolução interna. No PS3, o filtro de texturas não segue a coluna **Todos**, porque causa defeitos em alguns jogos, como pontos vermelhos no F1 2014. As escolhas são aplicadas na próxima abertura. Ao voltar para **Padrão do emulador**, o valor que estava no emulador antes da escolha é devolvido. Jogos com configuração própria no PCSX2 ou no RPCS3 continuam com a deles. O modo de exibição da sessão, como **Manter proporção**, é aplicado sobre a imagem que o emulador entrega. No Super Nintendo, **Filtro de tela** imita uma TV antiga, curva ou plana, ou suaviza os contornos dos desenhos. Para um jogo ter as próprias escolhas, abra os detalhes dele e clique em **Imagem e som deste jogo**.
- **Atalhos do teclado** ficam em **Configurações → Atalhos**. Com **Usar os mesmos em todos** ligado, as mesmas teclas salvam e carregam o estado, pausam, reiniciam, capturam a tela e controlam o som nos três consoles, a partir da próxima abertura. Desligar devolve os atalhos que cada emulador tinha. A tecla F11 fica para a tela cheia. No PS3, carregar abre o último estado salvo, e reiniciar também, quando existe um. Alguns jogos de PS3 ficam com defeitos na imagem depois disso (no F1 2014, o carro ficou escuro), então salve também dentro do jogo.
- **Atalhos do controle** funcionam durante o jogo, inclusive na tela cheia: segure **Select** e aperte **R1** para salvar o estado ou **L1** para carregá-lo, ou segure **Select + Start** por um segundo para encerrar. A mesma tela permite desligá-los.
- **Estados salvos** ficam guardados com imagem e data. **Estados salvos**, nos detalhes do jogo ou nas opções dele no Modo TV, abre o jogo a partir do escolhido. O EmulaGames guarda os dez últimos de cada jogo.
- **Backup dos saves**, em **Configurações**, guarda em um arquivo os cartões de memória do PS2 e os saves do PS3 e do Super Nintendo, e **Restaurar** os traz de volta. Antes de restaurar, os saves atuais são guardados em `backups`, no perfil do aplicativo. Os estados salvos ficam de fora, porque podem não abrir em outra versão do emulador.
- **BIOS do PS2** é detectada em `Desktop\Arquivos\emulador ps2\BIOS`. A seleção inicial é `scph39001.bin` (América do Norte). Em **Configurações**, é possível selecionar outra imagem detectada. **Iniciar BIOS** abre o menu do console e **Abrir emulador** abre a interface nativa do PCSX2 com a mesma BIOS configurada.
- **RPCS3** 0.0.44-20806 vem dentro do EmulaGames e é extraído em `emulators` no primeiro uso. Se já houver um RPCS3 no caminho configurado (o padrão é `Desktop\Arquivos\emulador ps3`), o integrado continua com os dados daquela pasta: firmware, saves, jogos instalados e configurações. Nada é copiado para outro lugar, por isso **não apague essa pasta**. Antes do primeiro uso de cada versão, as configurações e os dados dos usuários do PS3, com os saves, são copiados para `rpcs3-backup-<versão>`, no perfil do aplicativo. Sem uma instalação anterior, os dados ficam na subpasta `rpcs3` do perfil. **Configurações → Instalações e BIOS** mostra a pasta em uso e permite escolher outro RPCS3. O integrado não procura atualizações: as versões novas vêm com o EmulaGames. Na primeira abertura depois de instalar ou trocar de versão, o RPCS3 prepara os shaders, o que pode levar alguns minutos. A sessão avisa quando isso acontece, e as seguintes são rápidas. Os jogos abrem sem os menus, e **Encerrar** fecha a sessão sem pedir confirmação: salve no jogo antes. **Abrir emulador** dá acesso aos menus nativos, com as demais opções. Se o firmware não for detectado, **Configurações** mostra os botões **Baixar firmware**, que abre o site oficial da PlayStation, e **Instalar firmware**, que instala o arquivo `PS3UPDAT.PUP` baixado.
- **ares** 148 vem dentro do EmulaGames e é extraído em `emulators` no primeiro uso. As configurações, os saves e os estados salvos ficam na subpasta `ares` do perfil. Os jogos abrem só com a imagem. **F2** salva o estado e **F4** o carrega, e **Abrir emulador** permite trocar essas teclas. Os botões dos jogadores vêm sempre de **Configurações → Controles**. Conecte o controle antes de abrir o jogo na primeira vez: o EmulaGames memoriza o modelo para as próximas. Na primeira abertura de cada jogo, o EmulaGames copia o save do ZSNES (`.srm`) que estiver ao lado da ROM ou na antiga subpasta `zsnes`. Os estados salvos do ZSNES não são compatíveis.
- **Pastas de jogos** são aplicadas na próxima abertura do emulador. O PCSX2 recebe pastas recursivas no perfil do EmulaGames. O RPCS3 recebe os jogos externos identificados por número de série no arquivo `config/games.yml`.
- **Biblioteca** permite filtrar por console, buscar jogos e abrir arquivos. Para PS3 também é possível abrir uma pasta de disco com `PS3_GAME`.
- **Jogos de PC** aparecem após adicionar suas pastas em **Configurações → Pastas de jogos → Jogos de PC**. Você pode selecionar cada pasta de instalação ou a pasta que as reúne. A biblioteca agrupa os executáveis por pasta e escolhe automaticamente quando encontra um único candidato. Use **Selecionar executável** ou **Trocar executável** para definir manualmente o arquivo a abrir.

## Sessão de jogo

**Jogar** abre a sessão dentro do EmulaGames para jogos de PC e de console. A barra da sessão mostra o tamanho da imagem e oferece controles para minimizar, maximizar, restaurar e usar tela cheia. Arraste as bordas da janela do EmulaGames para redimensionar o painel. **Tela cheia** usa toda a área do monitor para o jogo, inclusive nos modos de escala. Pressione **F11** para voltar à exibição anterior.

- **Nativo** integra a janela do jogo. É o modo inicial dos emuladores.
- **Manter proporção** escala a imagem inteira com barras quando necessário. É o modo inicial dos jogos de PC.
- **Preencher painel** escala a imagem inteira nas duas direções. A proporção pode mudar.
- **PES 2020** usa a janela original do jogo dentro da sessão para preservar a entrada do teclado e do controle.

O EmulaGames guarda a exibição selecionada para cada jogo. Os modos de escala usam a composição de janelas do Windows. A compatibilidade da imagem e dos comandos varia conforme o modo de vídeo e o método de entrada do jogo. Para jogos de PC, comece no modo janela do próprio jogo. **Destacar** restaura a janela original quando o jogo abre um diálogo separado ou exige um modo de vídeo incompatível com a integração.

## Modo TV

Abra pelo menu lateral ou pelo botão **Modo TV**. O jogo abre direto em tela cheia, e o Modo TV volta quando a sessão termina. **F11** sai da tela cheia do jogo e mostra os controles da sessão.

As prateleiras reúnem os jogos recentes, os favoritos, todos os jogos e cada plataforma. Quando falta o emulador ou o executável, o jogo mostra o motivo.

| Ação | Controle | Teclado |
| --- | --- | --- |
| Navegar pelos jogos (segure para acelerar) | Direcional ou analógico esquerdo | ← → |
| Pular para outra letra | LT / RT | A / D |
| Trocar de prateleira | LB / RB | Q / E ou Page Up / Page Down |
| Jogar | A | Enter ou Espaço |
| Favoritar | Y | F |
| Abrir o menu | Start | M |
| Sair | B | Esc ou Backspace |

O menu tem busca com teclado na tela, um jogo sorteado em **Surpreenda-me**, atualização da biblioteca, modo claro ou escuro, Configurações, sair do Modo TV, fechar o EmulaGames e desligar o computador.

### Ao abrir o EmulaGames

Em **Configurações → Ao abrir o EmulaGames**, escolha como o programa começa:

- **Área de trabalho** abre na janela comum. É o modo inicial.
- **Modo TV** abre direto em tela cheia. O botão B abre o menu em vez de sair.
- **Automático** abre na janela comum e entra no Modo TV quando você aperta um botão do controle.

## Aparência

Em **Configurações → Aparência**, escolha o modo claro ou escuro e a cor do programa: azul, roxo, verde, vermelho ou laranja. O botão no topo da janela também alterna entre os modos. A escolha fica salva neste computador.

Nas plataformas, o sinal amarelo indica um aviso, como uma pasta de jogos ainda não adicionada. O sinal vermelho indica algo que impede o uso, como um emulador não encontrado.

## Atualização automática

O EmulaGames procura uma versão nova nas Releases do GitHub logo depois de abrir e a cada seis horas. A procura não começa durante um jogo. O download ocorre em segundo plano, e o arquivo só é aceito quando o tamanho e o SHA-256 correspondem aos informados pelo GitHub. A versão nova é instalada quando você fecha o aplicativo, ou na hora com **Reiniciar agora**, que fica indisponível durante um jogo. **Configurações → Atualização do EmulaGames** mostra a situação e permite procurar manualmente.

No EmulaGames instalado, os arquivos novos são conferidos antes da troca. Com **Reiniciar agora**, uma janela mostra o andamento, e a versão anterior volta se a nova não abrir em até quatro minutos. No executável portátil, a troca exige permissão de escrita na pasta do arquivo.

### Repositório privado

O repositório é público, e as atualizações não precisam de conta nem de código. Se ele voltar a ser privado, a procura falha e o campo do código de acesso do GitHub aparece em **Configurações → Atualização do EmulaGames**. O código só é usado quando o acesso público não funciona. Use um *fine-grained personal access token* limitado a esse repositório, com a permissão **Contents: Read-only**. O código é criptografado para o seu usuário do Windows, em `github-access.bin` no perfil do aplicativo, e é enviado somente a `api.github.com`. Quem mais usar o aplicativo com um repositório privado precisa de um código próprio.

## Dados do aplicativo

O perfil fica em `%APPDATA%\EmulaGames`, ou em `%APPDATA%\Estação Play` se essa pasta já existir. Ele guarda as preferências em `settings.json`, com uma cópia de segurança em `settings.json.bak`, os emuladores extraídos e os perfis deles, com cartões de memória e saves. Os dados do RPCS3 podem estar em outra pasta, como descrito acima. Atualizar ou remover o EmulaGames não altera esses dados, com exceção dos emuladores extraídos, que voltam no próximo uso. Os emuladores extraídos ocupam cerca de 80 MB em vez de 220 MB, porque o Windows os guarda compactados em discos NTFS.

## Desenvolver

Requer Windows x64, Node.js 24 ou superior e o .NET SDK 10.

```powershell
npm ci
npm run dev
```

| Comando | O que faz |
| --- | --- |
| `npm run dev` | Compila e abre o aplicativo |
| `npm start` | Abre a última compilação |
| `npm run web` | Serve a prévia da interface em `http://127.0.0.1:4173`; com `?demo`, usa uma biblioteca fictícia |
| `npm run typecheck` | Verifica os tipos |
| `npm test` | Executa os testes da interface |
| `npm run test:desktop` | Executa os testes do aplicativo Windows |
| `npm run build` | Compila em `build-app` |
| `npm run build:windows` | Gera em `dist` o instalador `EmulaGames-Setup.exe` e o portátil `EmulaGames.exe` |

O primeiro `build:windows` baixa o PCSX2 (26 MB), o ares (65 MB) e o RPCS3 (37 MB) das Releases oficiais, confere o SHA-256 e leva cerca de um minuto para compactá-los, com o `tar` do Windows 11. O resultado fica em `.emulators` para as próximas compilações. A versão e o conteúdo do pacote são definidos em `scripts/emulators.mjs`. Com `npm start`, os emuladores integrados só aparecem se a variável `EMULAGAMES_PACKAGE` indicar o caminho completo de um `EmulaGames.exe` gerado.

As pastas `.emulators`, `build-app`, `dist` e `dist-web` são geradas pelos comandos e ficam fora do Git. Cada `build:windows` bem-sucedido substitui a pasta `dist`. A emulação e o acesso às instalações funcionam só no aplicativo Windows, e as atualizações, só no EmulaGames instalado ou no executável portátil.

Os dois arquivos de `dist` têm o mesmo conteúdo: com `setup` no nome, o programa instala. A variável `EMULAGAMES_INSTALL_TEST` indica uma pasta para testar a instalação sem alterar os atalhos e os programas do Windows.

### Publicar uma versão

1. Aumente `version` em `package.json` e execute `npm run build:windows`.
2. Crie no GitHub uma Release com a tag `vX.Y.Z`, igual à versão, e anexe `dist/EmulaGames-Setup.exe` e `dist/EmulaGames.exe` com esses mesmos nomes. As atualizações usam o `EmulaGames.exe`, inclusive no programa instalado. Rascunhos e pré-lançamentos são ignorados.

O repositório das Releases é definido por `Repository` em `src/desktop/Infrastructure/Updates/GitHubReleases.cs`.

### Licenças de terceiros

O PCSX2 é um programa separado, distribuído sem modificações no código sob a [GPL-3.0](https://github.com/PCSX2/pcsx2/blob/v2.8.2/COPYING.GPLv3). O pacote deixa de fora o atualizador, as bibliotecas de gravação de vídeo e as traduções que não são em português do Brasil. As licenças acompanham o programa em `docs`, e o código-fonte da versão incluída está em [PCSX2/pcsx2](https://github.com/PCSX2/pcsx2/tree/v2.8.2).

O ares é distribuído sob a [licença ISC](https://github.com/ares-emulator/ares/blob/v148/LICENSE), sem modificações. O pacote leva só o que o Super Nintendo usa, com três filtros de tela e sem os dados dos outros consoles. A licença acompanha o programa em `LICENSE.txt`. Os filtros vêm em código-fonte, com a licença de cada um no próprio arquivo (GPL para os de TV antiga e MIT para o de contornos), e são carregados pela [librashader](https://github.com/SnowflakePowered/librashader), sob a MPL-2.0.

O RPCS3 é um programa separado, distribuído sem modificações no código sob a [GPL-2.0](https://github.com/RPCS3/rpcs3/blob/43cc2751/LICENSE). O pacote deixa de fora os programas de teste, dois temas da interface e as traduções que não são em português do Brasil. A licença acompanha o programa em `LICENSE.txt`, e o código-fonte da versão incluída está em [RPCS3/rpcs3](https://github.com/RPCS3/rpcs3/tree/43cc2751).

### Estrutura

- `src/desktop` contém o aplicativo Windows, em C#. `Domain` tem os modelos, e `Application` coordena a biblioteca, as preferências, as sessões de jogo e a atualização por meio de operações fornecidas pelos adaptadores.
- `src/desktop/Infrastructure` lê os jogos, prepara os perfis dos emuladores, grava as preferências, baixa as Releases e inicia processos.
- `src/desktop/Presentation` abre a janela WebView2, responde à interface e conecta os casos de uso aos adaptadores.
- `src/native` reúne os programas auxiliares: a ponte que integra a janela do jogo, o lançador portátil, que também instala, e o compactador dos emuladores.
- `src/presentation/renderer` separa telas, componentes, integração da interface e recursos gráficos. A interface usa os componentes do MUI. `theme/theme.ts` define as cores e os estilos comuns, e `theme/appearance.ts` guarda o modo e a cor escolhidos.
- `src/shared/desktop-api.ts` define o contrato entre a interface e o aplicativo, com os tipos de `src/domain`. As mensagens passam por `src/presentation/renderer/integration/webview.ts`.
- `tests` contém os testes da interface, e `tests/desktop`, os do aplicativo Windows.
- `scripts` compila e empacota o aplicativo. `scripts/design/controller-icon.ps1` permite regenerar os ícones da marca.
- `docs/images` contém as imagens deste arquivo.
