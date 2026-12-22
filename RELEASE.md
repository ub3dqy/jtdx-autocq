# AutoCQ 0.9.72

## Русский

Исправлена кнопка **BYPASS** в окне «Приборы IC-7300». В 0.9.71 она подсвечивалась сразу при ответе OFF. В этом состоянии нажатие могло включить тюнер.

- Теперь **BYPASS** всегда запрашивает отключение тюнера. Для автоматического согласования по-прежнему есть отдельная кнопка **TUNER**.
- Бирюзовый цвет показывает переход IC-7300 из ON в OFF после команды на той же частоте. Если статус остался прежним, панель сообщает «Обход не подтверждён».
- Журнал показывает частоту, запрошенную команду, ответ и последующие показания. Для проверки внешнего тюнера сверьтесь с его индикатором Bypass. IC-7300 не сообщает положение реле LDG.

## English

Fixed **BYPASS** in the IC-7300 meter window. In 0.9.71 an initial OFF reading lit the button, and clicking it could switch the tuner on.

- **BYPASS** now requests tuner OFF every time. **TUNER** still starts a matching cycle.
- A turquoise button shows that the IC-7300 changed from ON to OFF after the request on the same frequency. An unchanged reading leaves bypass unconfirmed.
- The log records the frequency, request, reply and subsequent readings. Check the Bypass LED on the external tuner. The IC-7300 does not report the LDG relay positions.
