# CrabTracker

**Português** · [English](README.en.md)

Mod gratuito para **Everything is Crab** que acompanha até 3 conquistas que você escolher e avisa, na hora de evoluir, quais cartas ajudam e quais estragam o plano.

**[⬇ Baixar a versão mais recente](https://github.com/viitus/CrabTracker/releases/latest)** · [Como instalar](#como-instalar) · [Como usar](#como-usar) · [Problemas comuns](#problemas-comuns) · [Como desinstalar](#como-desinstalar)

![Tela de evolução com a caixa da conquista e um selo de pré-requisito na carta Carapaça](docs/imagens/evolucao.jpg)

## Antes de instalar

- O mod é feito por fã. Não é oficial nem tem ligação com a Odd Dreams Digital.
- Ele **só lê** o jogo. Não desbloqueia conquistas, não muda a partida e não dá vantagem além dos avisos.
- Usar mods é por sua conta e risco. O jogo tem ranking e código contra trapaças, e não sabemos como ele trata partidas com mods.
- Funciona em **Windows de 64 bits**, com o jogo da **Steam**. Foi testado na versão **1.3.3** do jogo com o MelonLoader **0.7.5**, em um único computador.
- O mod segue o idioma do jogo: português quando o jogo está em português do Brasil, **inglês em todos os outros**.
- As conquistas de afinidade, Encanto, tamanho, esquiva e carcinização entraram na versão 0.5.0 e ainda foram pouco testadas em partida. Se um selo parecer errado, [avise](https://github.com/viitus/CrabTracker/issues).

## Como instalar

Você não precisa saber programar. São quatro etapas, feitas uma única vez.

### 1. Instale o .NET 6 da Microsoft

É um componente do Windows que o carregador de mods usa.

1. Baixe o [.NET Runtime 6.0.36 para Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/thank-you/runtime-6.0.36-windows-x64-installer), no site da Microsoft.
2. Abra o arquivo baixado e clique em **Install** (Instalar).

A Microsoft não atualiza mais o .NET 6, mas é a versão que o MelonLoader exige.

### 2. Instale o MelonLoader

É o programa que permite ao jogo carregar mods. É gratuito e de código aberto.

1. **Feche o jogo.**
2. Baixe o [MelonLoader.Installer.exe](https://github.com/LavaGang/MelonLoader.Installer/releases/latest/download/MelonLoader.Installer.exe), da página oficial.
3. Abra o instalador. O Windows pode mostrar um aviso por não conhecer o programa. Confira se você baixou pelo link acima antes de continuar.
4. Clique em **Everything is Crab** na lista. Se ele não aparecer, use **Add Game Manually** e escolha o arquivo `Everything is Crab.exe` na [pasta do jogo](#onde-fica-a-pasta-do-jogo).
5. Escolha a versão **0.7.5** e clique em **Install**.

### 3. Abra o jogo uma vez

1. Abra o jogo pela Steam, **com internet**.
2. Uma janela preta com texto aparece junto. É normal: é o MelonLoader preparando o jogo. A primeira vez pode levar alguns minutos.
3. Quando chegar ao menu principal, **feche o jogo**.

### 4. Coloque o CrabTracker

1. Na [página de downloads](https://github.com/viitus/CrabTracker/releases/latest), em **Assets**, baixe o arquivo **CrabTracker** que termina em `.zip`. Não baixe os que se chamam "Source code".
2. Clique no arquivo com o botão direito e escolha **Extrair Tudo**.
3. Dentro da pasta extraída há duas pastas: `Mods` e `UserData`. Copie as duas.
4. Abra a [pasta do jogo](#onde-fica-a-pasta-do-jogo) e cole. Se o Windows perguntar, aceite mesclar as pastas e substituir os arquivos.

No fim, deve ficar assim:

```text
Everything is Crab
├── Everything is Crab.exe
├── MelonLoader
├── Mods
│   └── CrabTracker.dll
└── UserData
    └── CrabTracker
        └── recipes.json
```

Abra o jogo e aperte **F8**. Se a lista de conquistas aparecer, deu certo.

### Onde fica a pasta do jogo

Na Steam, clique com o botão direito em **Everything is Crab** > **Gerenciar** > **Explorar arquivos locais**.

## Como usar

1. Aperte **F8** e clique na conquista que quer acompanhar. Clique de novo para desmarcar. As marcadas ficam à esquerda da lista. Passe o mouse sobre uma conquista para ver o card completo dela à direita, mesmo sem marcar. Role com a roda do mouse ou arrastando a barra, e feche com F8. Durante uma partida, ficam apagadas as que não valem nela (no Infinito, por exemplo); ainda dá para marcá-las para outra partida. O botão **Mostrar só as válidas**, no topo da lista, esconde as já feitas, as que conflitam com as marcadas e as que não dá para fazer agora, inclusive por falta de algo que você ainda não liberou no jogo.
2. A estrela marca as conquistas que têm avisos, e o troféu azul marca as que também existem na Steam. Nas outras, a caixa mostra a descrição e o progresso.
3. Jogue normalmente. Os avisos aparecem sozinhos. A conquista escolhida também aparece no canto do menu principal. Durante o jogo, a caixa mostra só os objetivos. Na pausa, nos pontos de interesse (como o Oásis) e nas telas de escolher evolução e especialização, ela cresce e mostra também as condições (por exemplo, se é preciso vencer a partida) e uma lista de evoluções opcionais que ajudam.
4. Para parar, aperte F8 e escolha **Nenhuma**.

### Várias conquistas ao mesmo tempo

Você pode marcar **até 3** conquistas para tentar na mesma partida. As que não cabem juntas ficam apagadas na lista e não podem ser marcadas. Passe o mouse para ver o motivo, por exemplo: "Conflita com Zen: uma pede causar dano e a outra proíbe". Se uma só dificulta a outra, o mod avisa e deixa você escolher.

O contador ao lado do nome acompanha o objetivo ao vivo, começando do zero: Cascoferas encantadas (0/10), cogumelos diferentes, Tamanho, Esquiva, dano da partida e outros. Quando a conquista tem um limite, ele aparece junto, como **85%, máx. 50%**. Alguns objetivos não têm número no jogo e ficam sem contador.

Com duas ou três marcadas, a caixa mostra uma linha por conquista durante o jogo e os objetivos de cada uma na escolha de evolução. O selo da carta mostra o aviso mais grave e o nome da conquista, como **BLOQUEIA: Tubarããão!**. Se o aviso vale para mais de uma, os nomes aparecem juntos, como **AJUDA: Amo tartarugas, Rebelde**. Quando não cabem todos, um "+1" conta os que faltam.

![Lista aberta com a tecla F8: o botão "Mostrar só as válidas" no topo, as conquistas marcadas à esquerda e a que está sob o mouse à direita](docs/imagens/lista.jpg)

### Durante a partida

| Selo na carta | O que quer dizer |
|---|---|
| **NECESSÁRIA** | É uma peça da conquista. No Cabeça-dura, é a carta com o ícone de DNA. |
| **PRÉ-REQUISITO** | Libera uma peça da conquista, direto ou em mais de uma etapa. |
| **BLOQUEIA** | Impede uma peça da conquista. Evite. |
| **AJUDA** | Facilita, mas não é obrigatória. |
| **ATRAPALHA** | Joga contra, sem impedir. |

Carta sem selo não interfere na conquista, até onde o mod sabe. Os selos também somem quando a conquista já saiu ou não dá mais nesta partida.

![Tela de especialização: Dominante bloqueia e Barbatana Caudal é necessária](docs/imagens/especializacao.jpg)

A caixa no canto superior direito mostra o que você já tem e o que falta. Na escolha de evolução, se uma peça depende de outras, a linha **Antes** mostra o caminho: "Antes: Braços ou Tentáculos 3, depois Pinça". Quando uma dica do jogo usa o mesmo lugar, a caixa encolhe e desce para baixo dela. Ela some nas telas que ocupam esse canto, como a de personagem, o códice e o fim da partida.

### Antes da partida

Nas telas de pressão, desafio e genética, o mod avisa o que a conquista exige. Os selos são **NECESSÁRIO**, **AJUDA**, **ATRAPALHA** e **IMPOSSÍVEL**. Passe o mouse sobre a opção para ver o motivo.

**Confira o modo.** Cada conquista só pode ser desbloqueada em certos modos: a maioria vale em partidas de Pressão e não vale em Desafios. O mod lê isso do jogo e mostra na lista do F8, nas telas de preparo e, se você já estiver no modo errado, na caixa durante a partida. No códice do jogo, é a linha "Desbloqueável em".

![Tela de genéticas: Vegano atrapalha e Expert ajuda a conquista do tubarão](docs/imagens/geneticas.jpg)

![Tela de Desafios: todos aparecem como impossíveis, porque a conquista do tubarão não vale em Desafios](docs/imagens/desafios.jpg)

## Problemas comuns

**O jogo não abre depois do MelonLoader.** Confira se instalou o .NET 6 **x64** (etapa 1). Se continuar, [desinstale](#como-desinstalar) para voltar ao jogo original.

**O jogo abre, mas F8 não faz nada.** Confira se `CrabTracker.dll` está em `Mods`, e não dentro de outra pasta. Em notebooks, tente **Fn + F8**. Espere o menu principal carregar.

**A lista abre, mas não há estrelas nem selos.** Falta o arquivo `recipes.json`. Ele deve estar em `UserData\CrabTracker`.

**O mod parou depois de uma atualização do jogo.** Atualizações podem quebrar mods. Veja se há versão nova aqui. Até lá, apague `Mods\CrabTracker.dll`.

**A caixa está em um lugar ruim.** Feche o jogo, abra `UserData\CrabTracker\config.json` no Bloco de Notas e mude `BoxRight` (distância da direita) e `BoxTop` (distância do topo). O arquivo aparece depois que você escolhe uma conquista. A tela inteira mede 480 x 270 nessa unidade.

**Outro problema.** [Abra uma issue](https://github.com/viitus/CrabTracker/issues) contando o que aconteceu e anexe `MelonLoader\Latest.log`, que fica na pasta do jogo. O arquivo pode conter seu nome de usuário do Windows; apague-o do texto se preferir.

## Como atualizar

Feche o jogo, baixe o novo `.zip` e repita a etapa 4. A conquista escolhida é mantida.

## Como desinstalar

**Só o CrabTracker:** com o jogo fechado, apague `Mods\CrabTracker.dll` e a pasta `UserData\CrabTracker`.

**Tudo, voltando ao jogo original:** com o jogo fechado, apague da pasta do jogo as pastas `MelonLoader`, `Mods`, `Plugins`, `UserData` e `UserLibs`, e o arquivo `winhttp.dll` (ou `version.dll`, conforme a versão do MelonLoader). Isso remove também outros mods. Depois, na Steam, use **Propriedades** > **Arquivos instalados** > **Verificar integridade dos arquivos**.

## Para quem programa

Requer o SDK do .NET 8 e o jogo com MelonLoader, aberto ao menos uma vez.

```powershell
dotnet build src\CrabTracker.Mod -c Release
```

```powershell
dotnet test src\CrabTracker.Tests
```

- Jogo em outra pasta: acrescente `-p:GameDir="D:\caminho\Everything is Crab"` à compilação.
- `src/CrabTracker.Core`: regras, sem depender do jogo. `src/CrabTracker.Mod`: leitura do jogo e interface.
- As exigências de cada conquista ficam em [recipes.json](src/CrabTracker.Mod/recipes.json). Correções são bem-vindas.

## Licença

O código está sob a [licença MIT](LICENSE). Everything is Crab, seus nomes, textos e imagens pertencem à Odd Dreams Digital.
