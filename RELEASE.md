# AutoCQ 0.9.70

## Русский

Исправлена блокировка кнопки «Сбросить защиту», когда IC‑7300 подтверждал приём с задержкой после переподключения OmniRig.

- Если после обрыва при передаче OmniRig ещё не подтверждает приём, проверьте TX на аппарате. AutoCQ продолжит проверку до 110 секунд без повторного сброса USB и перезапуска JTDX.
- Когда IC‑7300 и JTDX дважды подтвердят приём на одной частоте и проверка звука пройдёт, тревогу можно будет сбросить вручную. Если восстановление не удалось, «Приборы» подскажут дальнейшие действия.
- Во время тревоги показания больше не сменяются прочерками между частями одного опроса. Пороги защиты не изменились. Автомат остаётся выключенным.

## English

Fixed a disabled Reset protection button when the IC‑7300 took longer to confirm receive after an OmniRig reconnect.

- If OmniRig cannot confirm receive after a TX dropout, check TX on the radio. AutoCQ keeps checking for up to 110 seconds without another USB reset or JTDX restart.
- After two receive checks with matching frequencies, working CAT and an active JTDX audio input, you can reset the alarm manually. If recovery fails, the meters explain the next steps.
- Meter readings stay visible between parts of a single poll during an alarm. Protection thresholds are unchanged. Automation stays off.
