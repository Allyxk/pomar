<p align="center"><img src="imagens/logo.png" width="112" alt="Logo do Pomar: uma árvore preta sobre fundo branco"></p>

<h1 align="center">Pomar</h1>

<p align="center">Uma dock e uma barra superior para o Windows, em todos os seus monitores.</p>

![A área de trabalho com a barra superior no topo e a dock embaixo](imagens/visao-geral.png)

> **Aviso:** feito via vibecoding com Claude Opus 5.6, pelo Allyck dos Santos. O código foi escrito por IA. É um projeto independente, sem vínculo com Apple, Microsoft, Anthropic ou Havit, e é oferecido como está, sem garantias.

## O que é

O Pomar troca a barra do Windows por duas peças: uma dock com os seus aplicativos, embaixo, e uma barra fina com o estado do computador, em cima. Ao fechar o Pomar, a barra do Windows volta.

Na primeira vez que ele abre, um tour rápido mostra o que dá para fazer. Para rever, vá em **Ajustes > Sobre**.

## O que ele faz

### Dock

![A dock com um ícone ampliado e o nome do aplicativo](imagens/dock.png)

- Amplia os ícones ao passar o mouse e marca com um ponto os aplicativos abertos.
- Um clique abre o aplicativo; outro minimiza. Com várias janelas abertas, cada clique passa para a próxima.
- Arraste para os lados para mudar a ordem, ou para cima para tirar da dock.
- Clique com o botão direito num aplicativo aberto e escolha **Manter na dock** para fixar.
- Esconde-se quando uma janela chega até ela. Leve o mouse à borda de baixo da tela para ela voltar.

### Barra superior

![A barra superior com o calendário aberto](imagens/barra-superior.png)

- Data e hora com calendário, som, rede e bateria do notebook. Role o mouse sobre o ícone de som para mudar o volume.
- Nome do aplicativo em uso.
- Ícones dos programas em segundo plano, como Discord e Steam. Uma seta recolhe todos.

### Música e vídeo

![O painel de música com a capa e os botões](imagens/musica.png)

- Mostra no meio da barra o que está tocando no Spotify, no navegador ou em outro programa que avise o Windows.
- Tem botões de voltar, pausar e avançar. Quando o programa não permite uma ação, o botão fica apagado.

### Bluetooth e baterias

![O painel de Bluetooth com três aparelhos e a bateria de cada um](imagens/conexoes.png)

- Lista os aparelhos Bluetooth conectados, com a bateria dos que a informam ao Windows. Nem todo aparelho informa.
- Na barra aparece a carga de cada aparelho, até seis. Clique na porcentagem para ver os nomes.
- Um aparelho com adaptador USB que esteja dormindo continua com a última leitura, por até 12 horas.

Nos aparelhos que o Windows não lê sozinho, depende da marca:

| Aparelho | Situação |
| --- | --- |
| Havit H2015 Pro | Testado. Se o programa do fabricante estiver aberto, ele pode ocupar o adaptador e impedir a leitura. |
| Logitech com HID++ 2.0 | Mouses, teclados e outros que falam essa linguagem. A conversa foi testada num mouse com fio; a leitura da bateria, só com respostas simuladas. |
| Mouses ATK e VXE com adaptador "NK mouse NANO dongle" (373B:1216) | Testado. Outros adaptadores ATK com a mesma linguagem estão na lista do Pomar, mas não foram testados. |
| Aparelhos que seguem o padrão HID de bateria | Só testado com valores simulados. Poucos aparelhos com adaptador usam esse padrão. |
| Controle de PS4 (DualShock 4) | Testado por Bluetooth, com o controle já no modo completo. Por cabo, só com respostas simuladas. Veja a observação abaixo. |
| Outras marcas, com linguagem própria | Ainda não. |

**Controle de PS4 por Bluetooth:** ele começa num modo simples, que não envia a bateria. O Pomar a mostra quando um jogo ou a Steam já o colocou no modo completo. Para vê-la sempre, ligue **Ajustes > Barra superior > Controle de PS4 por Bluetooth**. Vem desligado porque, no modo completo, jogos que usam DirectInput podem deixar de reconhecer o controle até ele ser reconectado.

Quando o aparelho não informa a bateria, o Pomar não mostra nada. Alguns aparelhos da Logitech informam só a tensão, e o controle de PS4 conta de dez em dez; nesses, a porcentagem é uma estimativa e aparece com "~" na barra e "cerca de" no painel. Se você tem um aparelho que funcionou, ou que deveria e não funcionou, conte numa issue com a marca e o modelo.

### Ajustes

![A tela de ajustes na aba Aparência](imagens/ajustes.png)

- Tamanho dos ícones, ampliação, tema claro ou escuro e opacidade.
- Um monitor ou todos.
- Cada item da barra superior pode ser desligado.

Para abrir, clique na árvore, no canto da barra superior, ou com o botão direito num espaço vazio da dock, e escolha **Ajustes da dock…**.

## Instalar

1. Baixe o `Instalar-Pomar.exe` na [página de versões](https://github.com/Allyxk/pomar/releases/latest).
2. Abra o arquivo e clique em **Instalar**. Não pede administrador.

O instalador não tem assinatura digital, então o Windows pode mostrar o aviso "O Windows protegeu o computador". Para continuar, clique em **Mais informações** e em **Executar assim mesmo**. Se preferir não confiar num arquivo pronto, [compile o seu](#compilar).

## Atualizar

O Pomar procura uma versão nova ao abrir e uma vez por dia. Quando encontra, mostra um aviso com o botão **Atualizar**: ele baixa o instalador, confere o arquivo, instala e reabre. Nada é instalado sem o seu clique, e os ajustes continuam.

Para procurar na hora ou desligar a procura, vá em **Ajustes > Sobre**. Também dá para baixar o instalador novo e abrir por cima.

## Remover

Vá em **Configurações > Aplicativos > Aplicativos instalados**, procure por Pomar e clique em **Desinstalar**. A barra do Windows volta, e você escolhe se quer apagar também os ajustes.

Se a barra do Windows sumir e não voltar, abra e feche o Pomar. Se não resolver, reinicie o "Windows Explorer" no Gerenciador de Tarefas.

## Requisitos

- Windows 11 de 64 bits. Foi feito e testado no Windows 11 Pro, com dois monitores. No Windows 10 não foi testado.
- Nada mais para instalar: ele usa o .NET Framework 4.8, que já vem no Windows 11.

**Ainda não testado:** Bluetooth com aparelhos de verdade conectados, a bateria de aparelhos da Logitech, vídeo no navegador, e o headset carregando ou desligado. Se algo falhar, [abra uma issue](https://github.com/Allyxk/pomar/issues).

## Privacidade

O Pomar só acessa a internet para se atualizar: pergunta ao GitHub (`api.github.com`) qual é a versão mais nova, ao abrir e uma vez por dia, e baixa o instalador quando você clica em **Atualizar**. O pedido leva só o nome "Pomar", sem dados seus; como em qualquer acesso, o GitHub vê o seu endereço IP. Para desligar a procura automática, vá em **Ajustes > Sobre > Procurar sozinho**.

Os ajustes e o registro de erros ficam em `%APPDATA%\Pomar`, e o programa em `%LOCALAPPDATA%\Programs\Pomar`.

## Compilar

O código é C# com WPF e usa o compilador que já vem no Windows. Não precisa do Visual Studio.

```bat
compilar.cmd
```

O resultado fica na pasta `pronto`: `Pomar.exe` e `Instalar-Pomar.exe`. São o mesmo programa; o nome do arquivo decide se ele abre como dock ou como instalador.

| Arquivo | O que tem |
| --- | --- |
| `Hub.cs` | Entrada do programa e coordenação das janelas |
| `Dock.cs` | A dock |
| `TopBar.cs` | A barra superior e os painéis |
| `Extras.cs` | Música e Bluetooth |
| `Hid.cs`, `Fone.cs` | Bateria dos aparelhos que o Windows não lê: Logitech, ATK/VXE, padrão HID, controle de PS4 e Havit |
| `Update.cs` | Procura e instala versões novas |
| `Status.cs`, `Tray.cs`, `Bar.cs` | Som, rede e bateria; ícones dos programas; barra do Windows |
| `Settings.cs`, `Tour.cs`, `Setup.cs` | Ajustes, tour e instalador |
| `Art.cs`, `Logo.cs`, `Icone.cs` | Ícones e logo |
| `Config.cs`, `Native.cs` | Arquivo de ajustes e chamadas ao Windows |

### Publicar uma versão

1. Mude o número nos três lugares do começo do `Hub.cs` e compile.
2. Crie uma Release com a etiqueta `vX.Y.Z`, igual ao número do `Hub.cs`.
3. Anexe o `Instalar-Pomar.exe`, com esse nome exato, e os arquivos `LICENSE` e `LICENCAS-DE-TERCEIROS.md`.

O endereço do repositório fica em `Repo`, no `Update.cs`. Vazio, o Pomar não procura versões novas.

## Licença

[MIT](LICENSE). Você pode usar, modificar e distribuir, desde que mantenha o aviso de licença. O código de terceiros está em [LICENCAS-DE-TERCEIROS.md](LICENCAS-DE-TERCEIROS.md).

## Créditos

- A leitura da bateria do Havit H2015 Pro segue o protocolo documentado por Felipe Mayer em [havit-2015pro-monitor](https://github.com/FelipeMayerDev/havit-2015pro-monitor), de licença MIT. O texto da licença está em [LICENCAS-DE-TERCEIROS.md](LICENCAS-DE-TERCEIROS.md).
- A conversa com aparelhos da Logitech segue a [documentação pública do HID++ 2.0](https://github.com/Logitech/cpg-docs). Os detalhes que faltam nela e o formato do controle de PS4 foram consultados nos drivers do Linux. O formato dos mouses ATK e VXE foi consultado na documentação do [OpenMouse](https://github.com/OpenMouse-Project/mouse-protocol) e do [HaloBattery](https://github.com/HeyOkay/HaloBattery/pull/350). Nenhum código foi copiado.
- As imagens deste README usam dados de demonstração.
- Os nomes e ícones de outros programas pertencem aos seus donos.
