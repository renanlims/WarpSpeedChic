# WarpSpeedChic

Feche os apps em segundo plano antes de jogar.

[Read in English](README.md)

**[Baixar WarpSpeedChic.exe](https://github.com/renanlims/WarpSpeedChic/releases/latest/download/WarpSpeedChic.exe)** para Windows 10 ou 11, 64 bits. Não tem instalador.

![O app listando os programas abertos com a RAM e a VRAM que cada um usa](docs/screenshot-pt.png)

## Como usar

1. Abra o WarpSpeedChic e marque os apps que quer fechar. Ele lembra das suas escolhas.
2. Clique em **Ativar modo jogo** e abra o seu jogo.
3. Quando terminar, clique em **Parei de jogar** para reabrir o que foi fechado.

Os apps com a etiqueta **Sugerido** são apps comuns de segundo plano. Passe o mouse sobre um nome para ver onde o programa está. Nada é fechado sem você marcar.

O app está em português e em inglês. Ele segue o idioma de exibição do Windows: português se o Windows estiver em português, inglês em qualquer outro caso.

## "O Windows protegeu o computador"

O Windows mostra esse aviso para programas de fornecedores que ele não reconhece. Evitar isso geralmente exige pagar por um certificado de assinatura, que este projeto gratuito não tem. Para continuar, clique em **Mais informações** e depois em **Executar assim mesmo**. Se preferir não confiar em um download, leia o código aqui e [compile você mesmo](#compile-você-mesmo).

## O que esperar

- Primeiro o app pede que cada programa feche normalmente. Se algum continuar com uma janela aberta, talvez por ter algo não salvo, você decide antes de ele ser forçado. Programas sem janela, como os que ficam ao lado do relógio, são fechados direto.
- Os apps reabertos começam do zero. Podem não voltar exatamente para onde você estava.
- Nada é desinstalado nem desativado de forma permanente. A lista de apps fechados é esquecida quando você reinicia o PC.
- Componentes do Windows e programas conhecidos de antivírus e anti-cheat não aparecem na lista.
- Alguns apps, como Parsec e Tailscale, se reabrem sozinhos por meio de um serviço do Windows. Fechá-los exige permissão de administrador, e nada mais exige. Veja [Pular o aviso de administrador](#pular-o-aviso-de-administrador). Eles nunca são sugeridos, porque você pode depender deles para acesso remoto ou VPN.
- O Steam e os jogos nunca são sugeridos, porque fechar o Steam pode fechar o seu jogo.

## Pular o aviso de administrador

Se você fecha apps como Parsec ou Tailscale, o Windows pede permissão de administrador toda vez. Na primeira vez, o WarpSpeedChic explica isso e oferece **Sempre permitir**, para você aprovar uma vez só.

Essa opção adiciona duas coisas ao seu PC:

- uma cópia do app em `C:\Program Files\WarpSpeedChic`, onde só administradores podem alterá-la
- uma tarefa agendada do Windows chamada `WarpSpeedChic`, que executa essa cópia com permissões de sistema

A cópia só fecha ou abre apps que têm um serviço listado em [`src/catalog.txt`](src/catalog.txt) e recusa qualquer outra coisa. Outros programas da sua conta também poderiam usá-la para fechar ou abrir esses mesmos apps. O Windows pergunta mais uma vez depois de cada atualização do WarpSpeedChic, porque a cópia precisa ser trocada.

Para remover as duas, desmarque **Pular aviso de admin**. Faça isso antes de apagar o app.

## Privacidade

O app não coleta nada. Ele só acessa a internet para perguntar ao GitHub se existe uma versão nova, e só instala quando você clica no botão de atualizar. Desmarque **Buscar atualizações** para desligar isso. Suas escolhas ficam em `%APPDATA%\WarpSpeedChic`.

## Opiniões e contribuições

Você não precisa saber programar para ajudar. Basta ter uma conta gratuita no GitHub, e pode escrever em português ou inglês.

- **[Sugira um app](https://github.com/renanlims/WarpSpeedChic/issues/new?template=1-suggest-an-app.yml)** que deveria aparecer como **Sugerido**.
- **[Relate um problema](https://github.com/renanlims/WarpSpeedChic/issues/new?template=2-report-a-problem.yml)** se algo não fechou, não reabriu ou não funcionou.
- **[Compartilhe uma ideia ou opinião](https://github.com/renanlims/WarpSpeedChic/issues/new?template=3-share-an-idea.yml)**, inclusive sobre algo que achou confuso.

Um app não precisa estar na lista de sugeridos para ser fechado. Você já pode marcar qualquer app que aparece na janela.

### Adicione um app você mesmo

Se você já conhece o GitHub, pode editar a lista diretamente:

1. Abra [`src/catalog.txt`](https://github.com/renanlims/WarpSpeedChic/edit/main/src/catalog.txt) para editar. O GitHub cria uma cópia sua para você trabalhar.
2. Adicione uma linha abaixo do título certo: o nome do app e depois os nomes dos arquivos `.exe`, sem o `.exe`, com o principal primeiro. Por exemplo:

   ```text
   Epic Games Launcher | EpicGamesLauncher, EpicWebHelper |
   ```

3. Clique em **Propose changes**, depois em **Create pull request**, e conte como você testou.

Deixe vazia a parte depois do último `|`, a não ser que o app se reabra por meio de um serviço do Windows. Deixe de fora os jogos, porque fechá-los poderia encerrar o jogo de alguém. Para mudanças no código, rode os testes antes (veja abaixo).

## Compile você mesmo

Não precisa de nenhuma ferramenta extra, porque o Windows já vem com o compilador. Baixe o código, abra o PowerShell na pasta e rode:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

O app aparece em `dist`. Use `-Test` para rodar os testes.

## Licença

[MIT](LICENSE)
