# AutoCQ 0.9.74

## Русский

Исправлены ложные остановки при длительной работе IC-7300 через OmniRig.

- После каждого опроса AutoCQ освобождает ресурсы Windows. В предыдущей версии они накапливались, и через несколько дней опрос мог заметно замедлиться.
- Если IC-7300 ответил вовремя, задержка обновления окна больше не отменяет измерение. Возраст данных по-прежнему считается с начала запроса.
- При включённом восстановлении USB повторный опрос теперь работает и в режиме предупреждений по КСВ и мощности. Для повтора нужен свежий ответ IC-7300 с той же частотой и состоянием RX/TX, что в JTDX.

Сроки защиты не увеличены. При передаче без свежего ответа предел составляет три секунды. Даже с подтверждённой связью ожидание показаний ограничено четырьмя секундами с последнего измерения. Настройки защиты сохраняются.

## English

Fixed false stops during extended IC-7300 operation through OmniRig.

- AutoCQ releases Windows resources after each poll. In the previous version they accumulated and could slow polling after several days.
- A UI delay no longer discards a timely IC-7300 measurement. Its age still counts from the beginning of the request.
- With USB recovery enabled, the short retry now also works when SWR and power protection is set to warnings only. A recent IC-7300 reply must match the frequency and RX/TX state in JTDX.

The safety deadlines are unchanged. During TX, three seconds without a fresh reply triggers a stop. Even with confirmed contact, the limit is four seconds from the last measurement. Protection settings are preserved.
