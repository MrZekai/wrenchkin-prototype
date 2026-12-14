# MOTE-01 V1.2 · Modüler ana model

Koordinatlar metre cinsindendir. MOTE01_ROOT orijini (0, 0, 0). +Y yukarı, +Z ön, −Z arka. Blender sahne dönüşümü (X, −Z, Y). FBX birimi santimetredir.

| Seçenek | Tekerlek merkezi X | Y | Z | Yarıçap | Düz zeminde nominal root yüksekliği |
|---|---:|---:|---:|---:|---:|
| Compact | ±0,73 | −0,09 | ±0,64 | 0,32 | 0,41 m |
| Ridge | ±0,99 | −0,09 | ±0,64 | 0,46 | 0,55 m |

Merkez yüksekliği, yarıçap + 0,09 m olarak hesaplanır. Geometrinin tamamının en alt noktasına göre otomatik hizalama farklı sonuç verebilir. Compact lastiklerin alt sınırı −0,4099997 m, arka RECOVERY_HITCH parçasının alt sınırı −0,449 m. Compact nominal yükseklikte halka zeminin 39 mm altına iner. Gövdeyi 0,449 m’ye yükseltmek de lastikleri zeminden yaklaşık 39 mm kaldırır. Ridge lastiklerinin en alt noktası −0,5498871 m. Kaynak geometri ve root konumu korunmuştur.

## Parça seçimi

- WHEEL_VARIANTS altında WHEELS_COMPACT veya WHEELS_RIDGE seçilir. Her grubun dört tekerleği, dört LINK bağlantısı ve dört GUARD koruyucusu vardır. Her tekerlek kendi aks merkezinde döner.
- MOTOR_VARIANTS altında MOTOR_ECO veya MOTOR_CLIMB seçilir. Bağlantı (0, 0,04, −0,76).
- BATTERY_LEFT ve BATTERY_RIGHT altında aynı ailenin LIGHT veya LONG kasetleri birlikte seçilir. Merkezler (±0,405, 0,19, 0,276).
- CARRIER_VARIANTS altında CARRIER_MAST veya CARRIER_CRADLE seçilir. Montaj noktası (0, 0,178, −0,45). Yük soketleri CORE_SOCKET_MAST (0, 0,94, −0,45) ve CORE_SOCKET_CRADLE (0, 0,53, −0,45).

Varsayılan görünüm Ridge, Climb, Long ve Cradle. FBX’te alternatiflerin gerçek ölçekleri 1 olarak korunur. Bazı içe aktarıcılar FBX Visibility değerini dikkate almaz. Unity’de görünür olacak her aileden yalnızca bir seçeneği etkin tutun. GLB önizlemesinde varsayılan olarak kapalı seçeneklerin grup ölçeği (0, 0, 0) olur. Seçenek değiştirmek için mevcut seçeneğin grup ölçeğini sıfırlayın ve diğerininkini (1, 1, 1) yapın. Bu işlem ham mesh verisini değiştirmez.

Tek hiyerarşide 46 düğüm, 36 benzersiz mesh ve 8 materyal bulunur. Her seçimde 20 mesh görünür. Combinations.csv, 16 seçimin parça sayılarını ve yüksekliklerini içerir. Kaynak ve ikili dosya denetimleri Blender veya Unity içe aktarma testi yerine geçmez.
