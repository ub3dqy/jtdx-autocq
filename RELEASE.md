# AutoCQ 0.9.63

## Русский

Откройте **«Приборы IC-7300»** в главном окне. Через удалённый рабочий стол теперь видны частота, режим, фильтр, RX/TX, выходная мощность Po, КСВ, S-метр, ALC, компрессия, напряжение и ток. Панель можно закрепить поверх JTDX. На приёме сохраняются пиковые показания последней передачи.

При КСВ от 2,0 или нулевой мощности в течение двух секунд передачи в USB-D или LSB-D появится предупреждение. При потере данных живые шкалы погаснут. Опрос идёт через OmniRig Rig 1 только при открытой панели. Панель не отключает передачу и может пропустить короткие всплески.

Перед обновлением остановите автомат и закройте JTDX. [Как открыть панель и читать показания](https://github.com/ub3dqy/jtdx-autocq/blob/main/USER-GUIDE.md#приборы-ic-7300)

## English

Open **«Приборы IC-7300»** (IC-7300 meters) in the main window. The desktop panel shows frequency, mode, filter, RX/TX, output (Po), SWR, S-meter, ALC, compression, voltage and current. You can keep it above JTDX and see the last transmission’s peak readings after returning to receive.

The panel warns at SWR 2.0 or above and after two seconds of zero output during USB-D or LSB-D transmission. Live meters go blank when readings expire. Polling uses OmniRig Rig 1 only while the window is open. The panel cannot stop transmission and may miss brief spikes.

Stop automation and close JTDX before updating. [Open the panel and read the meters](https://github.com/ub3dqy/jtdx-autocq/blob/main/USER-GUIDE.en.md#ic-7300-meters)
