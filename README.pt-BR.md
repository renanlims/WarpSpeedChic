# WarpSpeedChic

Feche os apps em segundo plano antes de jogar.

[Read in English](README.md)

**[Baixar WarpSpeedChic.exe](https://github.com/renanlims/WarpSpeedChic/releases/latest/download/WarpSpeedChic.exe)** para Windows 10 ou 11, 64 bits. Não precisa instalar nada.

![O app listando os programas abertos com a RAM e a VRAM que cada um usa](docs/screenshot-pt.png)

## Como usar

1. Abra o WarpSpeedChic e marque os apps que quer fechar. Ele lembra das suas escolhas.
2. Clique em **Ativar modo jogo** e abra o seu jogo.
3. Quando terminar, clique em **Parei de jogar** para reabrir o que foi fechado.

Os apps com a etiqueta **Sugerido** são apps comuns de segundo plano. Passe o mouse sobre um nome para ver onde o programa está. Nada é fechado sem você marcar.

## "O Windows protegeu o computador"

O Windows mostra esse aviso para programas de fornecedores que ele não reconhece. Evitar isso geralmente exige pagar por um certificado de assinatura, que este projeto gratuito não tem. Para continuar, clique em **Mais informações** e depois em **Executar assim mesmo**. Se preferir não confiar em um download, leia o código aqui e [compile você mesmo](#compile-você-mesmo).

## O que esperar

- Primeiro o app pede que cada programa feche normalmente. Se algum continuar com uma janela aberta, talvez por ter algo não salvo, você decide antes de ele ser forçado. Programas sem janela, como os que ficam ao lado do relógio, são fechados direto.
- Os apps reabertos começam do zero. Podem não voltar exatamente para onde você estava.
- Nada é desinstalado nem desativado de forma permanente. A lista de apps fechados é esquecida quando você reinicia o PC.
- Componentes do Windows e programas conhecidos de antivírus e anti-cheat não aparecem na lista.
- Alguns apps, como Parsec e Tailscale, se reabrem sozinhos por meio de um serviço do Windows. Para fechá-los, o Windows pede permissão de administrador. Nada mais precisa dessa permissão. Eles nunca são sugeridos, porque você pode depender deles para acesso remoto ou VPN.
- O Steam e os jogos nunca são sugeridos, porque fechar o Steam pode fechar o seu jogo.

## Privacidade

O app não coleta nada. Ele só acessa a internet para perguntar ao GitHub se existe uma versão nova, e só instala quando você clica no botão de atualizar. Desmarque **Buscar atualizações** para desligar isso. Suas escolhas ficam em `%APPDATA%\WarpSpeedChic`.

## Sugira um app

Adicione uma linha em [`src/catalog.txt`](src/catalog.txt) e abra um pull request. Deixe de fora jogos e o Steam. O formato está explicado no começo do arquivo.

## Compile você mesmo

Não precisa de nenhuma ferramenta extra, porque o Windows já vem com o compilador. Baixe o código, abra o PowerShell na pasta e rode:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

O app aparece em `dist`. Use `-Test` para rodar os testes.

## Licença

[MIT](LICENSE)
