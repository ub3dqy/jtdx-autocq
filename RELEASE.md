# AutoCQ 0.9.83

## Русский

- В «Журнал и дипломы → Разбор сеанса» появился фильтр «Задержки и остановки». Выберите событие, чтобы увидеть подробности.
- При задержке показаний IC-7300 AutoCQ записывает этап опроса OmniRig, код команды CI-V и время ожидания. Если JTDX недавно записал QSO, в журнале будет видно, сколько времени с тех пор прошло.
- После аварийной остановки можно отдельно увидеть время обработки HaltTX в JTDX, снятия PTT по журналу и подтверждения приёма от IC-7300. Эти замеры сохраняются в XML сеанса и runtime.log.
- Пороги защиты и порядок остановки сохранены. При потере связи во время передачи проверьте TX на аппарате.

Для обновления остановите автомат и закройте JTDX. LogHX можно оставить открытым. Установите обновление через окно «Обновления», нажмите «1. Подготовить» и запустите JTDX обычным способом.

## English

- Open Review a session and check «Задержки и остановки» (Delays and stops). Select an event to see the details.
- When IC-7300 readings are late, AutoCQ records the OmniRig polling stage, CI-V command and elapsed time. The log also shows the time since a recent QSO entry in JTDX.
- After a protective stop, the timeline separates the JTDX HaltTX log entry, PTT Off and confirmed receive from the IC-7300. These timings are included in session XML and runtime.log.
- Protection thresholds and stop behavior are unchanged. If contact is lost during transmission, check TX on the radio.

To update, stop automation and close JTDX. LogHX can stay open. Install the release through Updates, click «1. Подготовить» (Prepare) and start JTDX as usual.
