# AutoCQ 0.9.84

## Русский

- Исправлена остановка мониторинга FT8 и FT4 после пропущенного декодирования. Если JTDX сохранил прежний позывной, AutoCQ блокирует самопроизвольный повтор вызова.
- По новому CQ или RR73 AutoCQ снова может выбрать эту станцию. Старая строка не запускает вызов. Входящие вызовы сохраняют приоритет, а пауза на пять минут начинается только после исчерпания лимита вызовов без ответа.
- Если JTDX сам включил «Разреш. Tx», AutoCQ отменяет повтор и ждёт подтверждения приёма. Ручной выбор двойным щелчком сохраняется. При передаче вне выбранной цели или отсутствии подтверждения остановки защита по-прежнему выключит автомат.

Для обновления остановите автомат и закройте JTDX. LogHX можно оставить открытым. Установите обновление через окно «Обновления», нажмите «1. Подготовить» и запустите JTDX обычным способом.

## English

- Fixed an unexpected stop in FT8 and FT4 monitoring after a missed decode. AutoCQ blocks JTDX from restarting an interrupted call when the old DX is still selected.
- AutoCQ can select the station again on a fresh CQ or RR73. Replaying the old line cannot trigger a call. Incoming callers keep priority and the five-minute pause starts only at the configured unanswered call limit.
- If JTDX turns Enable Tx back on by itself, AutoCQ cancels the repeat and waits for confirmation of receive mode. Manual double-clicks still work. An actual transmission outside the selected target or a missing stop confirmation still stops automation.

To update, stop automation and close JTDX. LogHX can stay open. Install the release through Updates, click «1. Подготовить» (Prepare) and start JTDX as usual.
