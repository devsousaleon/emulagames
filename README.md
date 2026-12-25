# EmulaGames

Biblioteca local de jogos de PC, PlayStation 2, PlayStation 3 e Super Nintendo no Windows 10/11 x64. A interface usa React, MUI e TypeScript. A lógica do aplicativo usa TypeScript. Os scripts de compilação usam JavaScript e a integração com janelas do Windows usa C#.

## Executar

Abra `dist/EmulaGames.exe` no Windows x64. O executável portátil inclui o Electron e usa as instalações de emuladores configuradas na aplicação.

A tela de abertura acompanha a extração dos arquivos, a inicialização do Chromium e a leitura das configurações e do catálogo.

## Gerar o executável portátil

```powershell
npm ci
npm run build:windows
```

O comando gera `dist/EmulaGames.exe`. A cada compilação bem-sucedida, a pasta `dist` é substituída pelo novo executável.

## Atualização automática

O executável portátil procura uma versão nova nas Releases do GitHub logo depois de abrir e a cada seis horas. A procura não começa durante um jogo. O download ocorre em segundo plano, e o arquivo só é aceito quando o tamanho e o SHA-256 correspondem aos informados pelo GitHub. A versão nova é instalada quando você fecha o aplicativo, ou na hora com **Reiniciar agora**, que fica indisponível durante um jogo. **Configurações → Atualização do EmulaGames** mostra a situação e permite procurar manualmente.

Para publicar uma versão:

1. Aumente `version` em `package.json` e execute `npm run build:windows`.
2. Crie no GitHub uma Release com a tag `vX.Y.Z`, igual à versão, e anexe `dist/EmulaGames.exe` com esse mesmo nome. Rascunhos e pré-lançamentos são ignorados.

O repositório das Releases é definido por `updateRepository` em `src/infrastructure/updates/github-releases.ts`. Executáveis gerados antes deste recurso precisam ser trocados manualmente uma vez. A troca exige permissão de escrita na pasta do executável.

Se o repositório for privado, informe um código de acesso do GitHub em **Configurações → Atualização do EmulaGames**. Use um *fine-grained personal access token* limitado a esse repositório, com a permissão **Contents: Read-only**. O código é criptografado para o seu usuário do Windows, em `github-access.bin` no perfil do aplicativo, e é enviado somente a `api.github.com`. Quem mais usar o aplicativo com um repositório privado precisa de um código próprio.

## Desenvolver

Na pasta do projeto, com Node.js 24 ou superior:

```powershell
npm ci
npm run dev
```

Depois da compilação, `npm start` abre a aplicação diretamente. `npm run web` serve a prévia da interface em `http://127.0.0.1:4173`. O acesso às instalações e a emulação funcionam no aplicativo Windows.

## Emuladores e biblioteca

O EmulaGames usa o perfil `%APPDATA%\EmulaGames` por padrão. Se já existir um perfil em `%APPDATA%\Estação Play`, o aplicativo continua usando esse perfil para preservar as configurações, os cartões de memória e os saves.

- **PCSX2** usa o executável local em `Desktop\Arquivos\emulador ps2\PlayStation 2`. Na primeira abertura, o EmulaGames cria um perfil portátil próprio na subpasta `pcsx2` do perfil do aplicativo. Configurações, cartões de memória e saves desse perfil ficam separados da instalação anterior.
- **BIOS do PS2** é detectada em `Desktop\Arquivos\emulador ps2\BIOS`. A seleção inicial é `scph39001.bin` (América do Norte). Em **Configurações**, é possível selecionar outra imagem detectada. **Iniciar BIOS** abre o menu do console e **Abrir emulador** abre a interface nativa do PCSX2 com a mesma BIOS configurada.
- **RPCS3** usa o executável local em `Desktop\Arquivos\emulador ps3`, com o firmware e as configurações da instalação. **Abrir emulador** dá acesso aos menus nativos, inclusive à instalação de firmware. Se o firmware não for detectado, **Configurações** mostra o botão **Baixar firmware**, que abre o site oficial da PlayStation, e os passos para instalá-lo.
- **ZSNES** usa `C:\Games\Super Nintendo\Emulador\zsnesw.exe` com um perfil próprio na subpasta `zsnes` do perfil do aplicativo. O catálogo começa vazio. Em **Configurações → Pastas de jogos → Super Nintendo**, o seletor sugere `C:\Games\Super Nintendo\Roms`. Depois da seleção, a biblioteca encontra as ROMs e o menu nativo **Game → Load** começa nessa pasta.
- **Pastas de jogos** são aplicadas na próxima abertura do emulador. O PCSX2 recebe pastas recursivas no perfil do EmulaGames. O RPCS3 recebe os jogos externos identificados por número de série no arquivo `config/games.yml`. O ZSNES recebe a pasta inicial em `zsnesw.cfg`.
- **Biblioteca** permite filtrar por console, buscar jogos e abrir arquivos. Para PS3 também é possível abrir uma pasta de disco com `PS3_GAME`.
- **Jogos de PC** aparecem após adicionar suas pastas em **Configurações → Pastas de jogos → Jogos de PC**. Você pode selecionar cada pasta de instalação ou a pasta que as reúne. A biblioteca agrupa os executáveis por pasta e escolhe automaticamente quando encontra um único candidato. Use **Selecionar executável** ou **Trocar executável** para definir manualmente o arquivo a abrir.

## Aparência

Em **Configurações → Aparência**, escolha o modo claro ou escuro e a cor do programa: azul, roxo, verde, vermelho ou laranja. O botão no topo da janela também alterna entre os modos. A escolha fica salva neste computador.

Nas plataformas, o sinal amarelo indica um aviso, como uma pasta de jogos ainda não adicionada. O sinal vermelho indica algo que impede o uso, como um emulador não encontrado.

## Sessão de jogo

**Jogar** abre a sessão dentro do EmulaGames para jogos de PC e de console. A barra da sessão mostra o tamanho da imagem e oferece controles para minimizar, maximizar, restaurar e usar tela cheia. Arraste as bordas da janela do EmulaGames para redimensionar o painel. **Tela cheia** usa toda a área do monitor para o jogo, inclusive nos modos de escala. Pressione **F11** para voltar à exibição anterior.

- **Nativo** integra a janela do jogo. É o modo inicial dos emuladores.
- **Manter proporção** escala a imagem inteira com barras quando necessário. É o modo inicial dos jogos de PC.
- **Preencher painel** escala a imagem inteira nas duas direções. A proporção pode mudar.
- **PES 2020** usa a janela original do jogo dentro da sessão para preservar a entrada do teclado e do controle.

O EmulaGames guarda a exibição selecionada para cada jogo. Os modos de escala usam a composição de janelas do Windows. A compatibilidade da imagem e dos comandos varia conforme o modo de vídeo e o método de entrada do jogo. Para jogos de PC, comece no modo janela do próprio jogo. **Destacar** restaura a janela original quando o jogo abre um diálogo separado ou exige um modo de vídeo incompatível com a integração.

O código-fonte pode ser transferido e usado com outras instalações. Os caminhos de executáveis e da BIOS podem ser selecionados em **Configurações**.

## Estrutura

- `src/domain` contém os modelos de jogos, configurações e sessões. Essa camada é independente de React, Electron e Windows.
- `src/application` coordena a atualização da biblioteca, a gravação das preferências e o ciclo de vida das sessões por meio de operações fornecidas pelos adaptadores.
- `src/infrastructure/games` separa catálogo e lançamento de PC e consoles. Os perfis e os formatos próprios dos emuladores ficam em `consoles/ps2`, `consoles/ps3` e `consoles/snes`.
- `src/infrastructure/settings` carrega e grava as preferências locais. `src/infrastructure/windows` inicia processos e reúne a ponte Win32 e o lançador portátil.
- `src/presentation/desktop` inicia o Electron e conecta as ações da interface aos casos de uso. `src/shared/desktop-api.ts` define o contrato dessa comunicação.
- `src/presentation/renderer` separa telas, componentes, integração da interface e recursos gráficos. A interface usa os componentes do MUI. `theme/theme.ts` define as cores e os estilos comuns, e `theme/appearance.ts` guarda o modo e a cor escolhidos.
- `tests` contém os testes automatizados, executados com `npm test`.
- `scripts` compila e empacota o aplicativo. `scripts/design/controller-icon.ps1` permite regenerar os ícones da marca.

Os casos de uso recebem os adaptadores no ponto de inicialização do Electron.

```powershell
npm run typecheck
npm test
npm run build
```
