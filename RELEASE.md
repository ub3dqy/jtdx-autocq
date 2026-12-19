# AutoCQ 0.9.64

## Русский

Добавлена автоматическая защита передачи IC-7300. Порог КСВ по умолчанию равен 2,0. Если в цифровом режиме выходная мощность Po пропала на две секунды, защита тоже сработает. Для изменения порогов откройте **«Приборы IC-7300» → «Настройки защиты»**. Установки сохраняются.

Окно приборов можно закрыть. При срабатывании AutoCQ останавливает автомат, отправляет Halt TX в JTDX и проверяет приём через OmniRig. Если станция продолжает передачу на той же частоте, AutoCQ пробует перевести IC-7300 на приём через CI-V. При обрыве USB проверьте TX на аппарате. После устранения причины нажмите **«Сбросить защиту»** и запустите сеанс вручную.

Перед обновлением остановите автомат и закройте JTDX. [Настройка защиты](https://github.com/ub3dqy/jtdx-autocq/blob/main/USER-GUIDE.md#защита-передачи-ic-7300)

## English

IC-7300 transmit protection is enabled by default. It trips at SWR 2.0 or higher, or after two seconds of zero output in data mode. Open **«Приборы IC-7300» → «Настройки защиты»** (Meters → Protection settings) to change the limits. Settings survive restarts.

You can close the meter window. On a trip, AutoCQ stops automation, sends Halt TX to JTDX and checks for receive through OmniRig. If the radio keeps transmitting on the same frequency, AutoCQ attempts to return it to receive over CI-V. If USB fails, check TX on the radio. After fixing the problem, click **«Сбросить защиту»** (Reset protection) and start a new session manually.

Stop automation and close JTDX before updating. [Set up protection](https://github.com/ub3dqy/jtdx-autocq/blob/main/USER-GUIDE.en.md#ic-7300-transmit-protection)
