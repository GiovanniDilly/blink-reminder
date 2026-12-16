# Blink Reminder

**Lembretes para piscar, mexer as pernas e fazer pausas durante o trabalho no Windows.**

O Blink Reminder é um utilitário em C# e Windows Forms que fica na bandeja do sistema, sem janela principal. Os avisos ficam centralizados junto à borda inferior da área útil de cada monitor. Eles deixam os cliques passar e não tiram o foco da aplicação em uso. A lista de monitores é atualizada quando a configuração de vídeo muda.

## Como funciona

| Lembrete | Frequência padrão | Duração | Nível inicial |
| --- | --- | --- | --- |
| **Piscar** | A cada 2 minutos | 6 segundos | Discreto |
| **Panturrilha** | A cada 5 minutos | 1 minuto | Quase invisível |
| **Pausa 20-20-20** | A cada 20 minutos | 20 segundos, com contagem regressiva | Normal |
| **Levantar e andar** | A cada 60 ou 30 minutos | 5 minutos, com contagem regressiva | Forte |

- **Panturrilha:** sentado, bata os calcanhares ou balance as pernas em ritmo rápido enquanto o aviso estiver na tela. Dá para continuar trabalhando.
- **Pausa 20-20-20:** desvie o olhar da tela e olhe para algo a cerca de 6 metros. A contagem indica a duração da pausa; não é necessário acompanhá-la.
- **Levantar e andar:** a pausa não bloqueia o computador. Use **Encerrar pausa** para terminá-la antes ou **Adiar caminhada por 15 minutos**, uma vez por caminhada.

Só um aviso aparece por vez. As duas pausas têm prioridade: nenhum outro lembrete as substitui. Se um lembrete vencer enquanto outro estiver na tela, ele espera a vez, por até um minuto, ou até o fim da pausa. O aplicativo permite apenas uma instância por sessão do Windows.

### Níveis de alerta

Cada lembrete tem o próprio nível, escolhido no submenu dele. A escolha mostra uma prévia e fica salva.

| Nível | Aparência |
| --- | --- |
| **Desligado** | Não aparece sozinho, mas ainda pode ser pedido pelo menu |
| **Quase invisível** | Linha fina e translúcida na borda inferior, sem texto, por pelo menos 12 segundos |
| **Discreto** | Só a etiqueta com o texto |
| **Normal** | Etiqueta e uma faixa que acende e apaga uma vez, na borda inferior e em parte das laterais |
| **Forte** | Etiqueta grande e uma moldura em toda a área útil, que pulsa três vezes |

A cor identifica o lembrete: azul para piscar, verde para panturrilha, violeta para a pausa 20-20-20 e laranja para andar. O tom e a frase variam de tempos em tempos, para que o aviso não passe a ser ignorado.

### Quando os avisos esperam

- **Você se afastou:** 5 minutos sem usar teclado ou mouse contam como caminhada, e o intervalo recomeça. Assistir a uma reunião ou a um vídeo sem tocar no computador tem o mesmo efeito.
- **Tela cheia:** os lembretes automáticos esperam o fim de apresentações, jogos e outros aplicativos em tela cheia. Desmarque **Segurar avisos em tela cheia** se você costuma trabalhar assim, por exemplo em uma área de trabalho remota.
- **Silêncio:** **Silenciar por 30 minutos** suspende os lembretes automáticos e desabilita os comandos manuais. Uma pausa já iniciada segue até o fim. Os intervalos recomeçam quando o silêncio termina ou ao selecionar **Retomar lembretes**.

### De onde vêm os tempos

Os estudos são pequenos e de curto prazo. Eles orientam os tempos padrão, mas não garantem resultado.

- **Panturrilha:** mexer as pernas 1 minuto a cada 5 preservou a função vascular durante 3 horas sentado ([Morishima et al., 2016](https://pmc.ncbi.nlm.nih.gov/articles/PMC4967200)).
- **Levantar e andar:** 5 minutos a cada 30 foi a melhor dose testada para a glicose. A cada 60, houve melhora de humor e cansaço, mas não da glicose ([Universidade Columbia, 2023](https://www.cuimc.columbia.edu/node/25711)).
- **Pausa 20-20-20:** a evidência é fraca. Um estudo com pausas de 20 segundos encontrou [pouco ou nenhum apoio](https://cm.healio.com/news/optometry/20230120/study-provides-little-or-no-support-that-20second-breaks-alleviate-digital-eye-strain) para a regra.
- **Níveis de alerta:** ajustar a intensidade do aviso à utilidade dele reduziu o incômodo em um experimento com 20 pessoas ([Gluck, 2006](https://www.cs.ubc.ca/labs/imager/th/2006/GluckMScThesis/GluckMScThesis.pdf)).

## Executar a partir do código-fonte

**Requisitos:** Windows e o SDK do **.NET 11**, conforme o target `net11.0-windows` do projeto. Se o target mudar, use a versão indicada em `BlinkReminder.csproj`.

Na pasta que contém `BlinkReminder.csproj`, execute no PowerShell:

```powershell
dotnet run --project .\BlinkReminder.csproj
```

Procure o ícone na bandeja do sistema, inclusive entre os ícones ocultos. Clique com o botão direito e abra o submenu de um lembrete para pedir um aviso na hora, como **Lembrar de piscar agora**, ou para escolher o nível de alerta. Use **Sair** para fechar o aplicativo.

## Gerar o executável

Para publicar uma versão autocontida para Windows x64, que não exige uma instalação separada do runtime .NET na máquina de destino:

```powershell
dotnet publish .\BlinkReminder.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false
```

Por padrão, a saída ficará em `bin\Release\net11.0-windows\win-x64\publish\`. Use o `BlinkReminder.exe` dessa pasta, não o executável intermediário em `bin\Release`.

Se a publicação falhar no estágio `GenerateBundle`, tente sem o empacotamento em arquivo único:

```powershell
dotnet publish .\BlinkReminder.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false
```

Nesse caso, mantenha **todo o conteúdo da pasta `publish`** junto ao executável.

## Iniciar com o Windows (opcional)

1. Copie a saída publicada para uma pasta permanente, como `%LOCALAPPDATA%\BlinkReminder`, e teste `BlinkReminder.exe`.
2. Pressione **Win + R**, digite `shell:startup` e pressione **Enter**.
3. Crie nessa pasta um **atalho** para o `.exe` na pasta permanente.
4. Para confirmar, encerre a sessão do Windows e entre novamente. Verifique se o ícone apareceu na bandeja sem abrir o programa manualmente.

Para desativar a inicialização automática, remova somente o atalho. Para atualizar o aplicativo, encerre-o pela bandeja e substitua os arquivos publicados na mesma pasta.

## Personalizar

- **Pelo menu:** o nível de cada lembrete, o intervalo da caminhada e a espera em tela cheia ficam em `%APPDATA%\BlinkReminder\settings.json`. Para voltar ao padrão, feche o aplicativo e apague esse arquivo.
- **Tempos, frases e cores:** ajuste `ReminderCatalog.cs` e recompile. Se alterar a pausa 20-20-20, revise também o nome exibido no menu e a documentação da regra.
- **Ícone:** substitua `blink.ico` ao lado do `.csproj` e recompile. O projeto já incorpora esse arquivo ao executável. A bandeja usa o ícone do executável, com um ícone padrão como alternativa.

## Desenvolvimento

O [AGENTS.md](AGENTS.md) traz o mapa do código, os comportamentos que devem ser preservados e o roteiro de validação manual no Windows.

O Blink Reminder é um lembrete de hábitos, não um dispositivo médico.
