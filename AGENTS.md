# AGENTS.md · Blink Reminder

Estas instruções se aplicam a todo o repositório. O Blink Reminder é um utilitário de bandeja para Windows, escrito em C# com Windows Forms. Priorize alterações pequenas, verificáveis e proporcionais ao escopo do projeto.

## Antes de alterar

1. Leia `BlinkReminder.csproj` para confirmar o target, as opções de publicação e o caminho do ícone. Use o projeto e a implementação atuais como fonte de verdade; se a documentação divergir, corrija-a junto com a mudança relevante.
2. Leia `BlinkReminderContext.cs` e os componentes envolvidos antes de propor abstrações. Preserve alterações locais e evite refatorações que não ajudem a tarefa.
3. Não introduza dependências, serviços em segundo plano, telemetria, acesso à rede ou configuração automática de inicialização sem solicitação explícita. Não publique releases, faça push ou altere o Startup ou o Registro como parte da validação.

## Mapa do código

| Componente | Responsabilidade |
| --- | --- |
| `Program` | Ponto de entrada STA, mutex nomeado por sessão e inicialização do loop WinForms. |
| `BlinkReminderContext` | Ciclo de vida do aplicativo e coordenação entre agenda, aviso na tela e bandeja. |
| `ReminderCatalog.cs` | Lembretes e níveis de alerta: tempos padrão, textos, frases e cores. |
| `ReminderScheduler` | Decide qual lembrete está na vez. Não usa timers nem WinForms; recebe o horário de quem chama. |
| `ActiveNotice` | Estado do aviso atual: origem, duração, contagem regressiva e aparência. |
| `NoticeDisplay` | Mostra um aviso em todos os monitores, anima a borda e acompanha mudanças de vídeo. |
| `NoticeWindows.cs` | Janelas `BlinkForm` (etiqueta) e `EdgeForm` (borda), posicionadas em um monitor sem ativação. |
| `TrayMenu` | Ícone e menu da bandeja. Apenas informa as escolhas; o contexto decide o que fazer. |
| `ReminderSettings` | Preferências do menu em `%APPDATA%\BlinkReminder\settings.json`. |
| `UserActivity` | Consulta ao Windows sobre inatividade e tela cheia. |
| `BlinkReminder.csproj` | Target Windows, configuração WinForms, metadados e ícone do executável, quando configurado. |

## Comportamentos a preservar

- **Instância única por sessão:** mantenha o mutex vivo durante `Application.Run`. Uma segunda execução deve sair sem criar ícone, formulário ou timers. Depois de **Sair**, o aplicativo deve poder ser aberto novamente.
- **Avisos sem interromper o trabalho:** use a `WorkingArea` de cada monitor. Centralize a etiqueta junto à borda inferior, inclusive com coordenadas negativas, escalas diferentes ou barra de tarefas em outro lado. Os avisos devem deixar os cliques passar, sem tomar o foco nem adicionar uma entrada à barra de tarefas.
- **Um aviso por vez, com prioridade para as pausas:** nenhum lembrete ou prévia pode substituir nem ocultar o 20-20-20 ou a caminhada. Um segundo pedido de pausa, manual ou automático, não deve sobrepor ou reiniciar a pausa em andamento; só **Encerrar pausa**, **Adiar caminhada**, desligar o lembrete, a ausência do usuário (na caminhada) ou a tela cheia a interrompem. Ao terminar a pausa, esconda os avisos e permita o próximo lembrete.
- **Tempos padrão:** piscar a cada 2 minutos por 6 segundos; panturrilha a cada 5 minutos por 1 minuto; 20-20-20 a cada 20 minutos por 20 segundos; caminhada a cada 60 ou 30 minutos por 5 minutos. Para mudanças na contagem regressiva, prefira calcular o tempo restante com base no tempo decorrido, sem presumir que todo `Tick` chegue no instante esperado.
- **Níveis de alerta:** cada lembrete tem o próprio nível. Nenhum nível pode tomar o foco ou bloquear cliques, e a borda não deve piscar mais de três vezes por segundo.
- **Presença:** 5 minutos sem teclado ou mouse equivalem a uma caminhada. Em tela cheia, avisos automáticos esperam; pedidos manuais e prévias continuam aparecendo.
- **Preferências:** um arquivo ausente ou inválido resulta nos valores padrão, e uma falha ao salvar não pode encerrar o aplicativo.
- **Ciclo de vida:** mantenha operações de UI no thread WinForms. Centralize o encerramento para parar e descartar timers, formulários, menu e `NotifyIcon` uma única vez. Não leia nem altere o ícone da bandeja depois de descartá-lo. Se carregar um `Icon` próprio, descarte-o quando deixar de ser usado; não descarte o fallback compartilhado de `SystemIcons`.

## Validação

Na pasta do projeto, no Windows, com o SDK compatível com o `.csproj`:

```powershell
dotnet build .\BlinkReminder.csproj -c Release
dotnet run --project .\BlinkReminder.csproj
```

Ao alterar a publicação ou o ícone, gere o executável com o comando do [README.md](README.md) e teste a saída publicada. Um build bem-sucedido não valida foco, bandeja, DPI ou múltiplos monitores.

### Roteiro manual

- [ ] Abrir o aplicativo; confirmar que há um ícone na bandeja e que não aparece uma janela principal.
- [ ] Abrir novamente enquanto ele roda; confirmar que apenas uma instância permanece.
- [ ] Usar **Lembrar de piscar agora**; conferir posição e duração em cada monitor, sem perder o foco da janela de trabalho.
- [ ] Em cada lembrete, escolher os níveis um a um; conferir a prévia em cada tela, a cor do lembrete e se os cliques chegam à janela coberta pela borda e pela etiqueta.
- [ ] Fechar e abrir o aplicativo; confirmar que os níveis, o intervalo da caminhada e a opção de tela cheia foram mantidos.
- [ ] Usar **Iniciar 20-20-20 agora**; conferir contagem e desaparecimento. Durante a pausa, solicitar um lembrete de piscar e iniciar outra pausa; nenhum dos dois deve interromper a pausa em andamento.
- [ ] Usar **Levantar e andar agora**; conferir a contagem, **Adiar caminhada por 15 minutos** (disponível uma vez) e **Encerrar pausa**.
- [ ] Abrir uma apresentação ou um vídeo em tela cheia; confirmar que os lembretes automáticos esperam e voltam ao sair dela.
- [ ] Ficar 5 minutos sem usar o computador; confirmar que o intervalo da caminhada recomeça.
- [ ] Selecionar **Sair** durante um aviso; conferir que o ícone e o processo somem e que é possível reabrir o aplicativo.
- [ ] Usar **Silenciar por 30 minutos**; conferir que os lembretes ficam suspensos e voltam ao retomar manualmente ou ao expirar o silêncio.
- [ ] Conectar ou desconectar um monitor com o aplicativo aberto e conferir a posição e a quantidade de avisos, inclusive durante uma pausa em andamento.
- [ ] Se a alteração envolver DPI, repetir com monitores em escalas diferentes. Se envolver empacotamento, confirmar o ícone no Explorer e a execução a partir de `publish`.

Se não houver Windows com sessão gráfica disponível, informe quais verificações ficaram pendentes. Não declare testes manuais como executados. Ao concluir, liste os arquivos alterados, o que foi validado e eventuais limitações.

## Higiene do repositório

Não versione `bin/`, `obj/`, a saída de `publish`, atalhos locais (`.lnk`), segredos, caminhos pessoais ou dados corporativos. Versione `blink.ico` se ele for referenciado pelo `.csproj`. Mantenha comandos, requisitos e comportamento documentado no README em sincronia com o código.
