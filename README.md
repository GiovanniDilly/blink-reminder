# Blink Reminder

**Um lembrete discreto para piscar e fazer pausas visuais durante o trabalho no Windows.**

O Blink Reminder é um utilitário em C# e Windows Forms que fica na bandeja do sistema, sem janela principal. Os avisos ficam centralizados junto à borda inferior da área útil de cada monitor. Eles deixam os cliques passar e não tiram o foco da aplicação em uso. A lista de monitores é atualizada quando a configuração de vídeo muda.

## Como funciona

| Lembrete | Frequência padrão | Duração |
| --- | --- | --- |
| **Piscar** | A cada 2 minutos | 6 segundos |
| **Pausa 20-20-20** | A cada 20 minutos | 20 segundos, com contagem regressiva |

Na pausa 20-20-20, desvie o olhar da tela e olhe para algo a cerca de 6 metros durante 20 segundos. A contagem indica a duração da pausa; não é necessário acompanhá-la na tela. Durante a pausa, o lembrete de piscar é ignorado, e o aplicativo permite apenas uma instância por sessão do Windows.

No lembrete **PISQUE** e no início da pausa **20-20-20**, uma faixa azul-clara de 7 pixels percorre a borda inferior e sobe 160 pixels pelas duas laterais. Essas medidas acompanham a escala de cada tela. A faixa acende e apaga uma vez ao longo de 2,6 segundos. A etiqueta de **PISQUE** permanece visível por 6 segundos.

## Executar a partir do código-fonte

**Requisitos:** Windows e o SDK do **.NET 11**, conforme o target `net11.0-windows` do projeto. Se o target mudar, use a versão indicada em `BlinkReminder.csproj`.

Na pasta que contém `BlinkReminder.csproj`, execute no PowerShell:

```powershell
dotnet run --project .\BlinkReminder.csproj
```

Procure o ícone na bandeja do sistema, inclusive entre os ícones ocultos. Clique com o botão direito e use **Lembrar de piscar agora** ou **Iniciar 20-20-20 agora** para testar os avisos. Use **Sair** para fechar o aplicativo.

**Silenciar por 30 minutos** suspende os lembretes automáticos e desabilita os comandos manuais. Uma pausa 20-20-20 já iniciada segue até o fim. Os intervalos recomeçam quando o silêncio termina ou ao selecionar **Retomar lembretes**.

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

- **Intervalos:** ajuste `ReminderInterval`, `ReminderDuration`, `BreakInterval` e `BreakDurationSeconds` em `Program.cs`. Depois, recompile. Se alterar a duração da pausa, revise também o nome exibido no menu e a documentação da regra 20-20-20.
- **Ícone:** substitua `blink.ico` ao lado do `.csproj` e recompile. O projeto já incorpora esse arquivo ao executável. A bandeja usa o ícone do executável, com um ícone padrão como alternativa.

## Desenvolvimento

O projeto mantém a lógica de inicialização, lembretes e posicionamento em `Program.cs`. O [AGENTS.md](AGENTS.md) descreve os comportamentos que devem ser preservados e o roteiro de validação manual no Windows.

O Blink Reminder é um lembrete de hábitos, não um dispositivo médico.
