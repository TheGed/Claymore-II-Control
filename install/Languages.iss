; v1.11 (D8): the installer's own texts in the app's languages. Inno Setup's wizard texts come from its own .isl
; files; Chinese has no official .isl, so a Chinese Windows gets the English wizard (the app itself is in Chinese).
; Included by ClaymoreIIControl.iss. Keep the placeholders: none here; %n = new line in Inno messages.

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"; InfoBeforeFile: "info\en.txt"
Name: "tr"; MessagesFile: "compiler:Languages\Turkish.isl"; InfoBeforeFile: "info\tr.txt"
Name: "de"; MessagesFile: "compiler:Languages\German.isl"; InfoBeforeFile: "info\de.txt"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"; InfoBeforeFile: "info\fr.txt"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"; InfoBeforeFile: "info\es.txt"
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"; InfoBeforeFile: "info\ptbr.txt"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"; InfoBeforeFile: "info\ru.txt"
Name: "ja"; MessagesFile: "compiler:Languages\Japanese.isl"; InfoBeforeFile: "info\ja.txt"
Name: "ko"; MessagesFile: "compiler:Languages\Korean.isl"; InfoBeforeFile: "info\ko.txt"
Name: "pl"; MessagesFile: "compiler:Languages\Polish.isl"; InfoBeforeFile: "info\pl.txt"
Name: "it"; MessagesFile: "compiler:Languages\Italian.isl"; InfoBeforeFile: "info\it.txt"

[Messages]
en.FinishedHeadingLabel=Installation complete
en.ClickFinish=Click Finish to close Setup.

[CustomMessages]
en.StartGroup=Start the keyboard lighting with Windows:
en.StartNow=Right after I sign in (fastest)
en.StartDelay=30 seconds after I sign in
en.StartOff=Off — I start it myself
en.ShortcutsGroup=Shortcuts:
en.DesktopIcon=Create a desktop shortcut
en.UpdatesGroup=Updates:
en.Updates=Check for app updates (at start and once a day; nothing installs without your click)
en.Launch=Launch Claymore II Control
en.OpenRgbPage=Open the OpenRGB download page
en.GitHubPage=Open the Claymore II Control project page on GitHub
en.Installed=Claymore II Control has been installed and the keyboard lighting is active.
en.RgbFound=OpenRGB was found on this PC. To sync the keyboard with the rest of your RGB lighting, select OpenRGB under Lighting in Claymore II Control.
en.RgbMissing=Optional: install OpenRGB (free) to sync the keyboard with the rest of your RGB lighting, such as fans, memory and motherboard.
en.WakeHint=Recommended: so the keyboard responds after sleep, open Device Manager, go to Keyboards, and for each HID Keyboard Device of the Claymore II enable "Allow this device to wake the computer" under Power Management.
en.DeleteData=Also delete your settings, profiles, presets and macros?
en.KeepData=Choose No to keep them for a later install.

tr.StartGroup=Klavye aydınlatmasını Windows ile başlat:
tr.StartNow=Oturum açar açmaz (en hızlı)
tr.StartDelay=Oturum açtıktan 30 saniye sonra
tr.StartOff=Kapalı — kendim başlatırım
tr.ShortcutsGroup=Kısayollar:
tr.DesktopIcon=Masaüstü kısayolu oluştur
tr.UpdatesGroup=Güncellemeler:
tr.Updates=Uygulama güncellemelerini denetle (açılışta ve günde bir kez; siz tıklamadan hiçbir şey yüklenmez)
tr.Launch=Claymore II Control'ü başlat
tr.OpenRgbPage=OpenRGB indirme sayfasını aç
tr.GitHubPage=Claymore II Control'ün GitHub proje sayfasını aç
tr.Installed=Claymore II Control yüklendi ve klavye aydınlatması çalışıyor.
tr.RgbFound=Bu bilgisayarda OpenRGB bulundu. Klavyeyi diğer RGB aydınlatmanızla eşitlemek için Claymore II Control'de Aydınlatma altında OpenRGB'yi seçin.
tr.RgbMissing=İsteğe bağlı: klavyeyi fanlar, bellek ve anakart gibi diğer RGB aydınlatmanızla eşitlemek için OpenRGB'yi (ücretsiz) yükleyin.
tr.WakeHint=Önerilir: klavyenin uykudan sonra yanıt vermesi için Aygıt Yöneticisi'ni açın, Klavyeler'e gidin ve Claymore II'nin her HID Klavye Aygıtı için Güç Yönetimi altında "Bu aygıtın bilgisayarı uyandırmasına izin ver"i açın.
tr.DeleteData=Ayarlarınız, profilleriniz, hazır ayarlarınız ve makrolarınız da silinsin mi?
tr.KeepData=Daha sonraki bir kurulum için saklamak üzere Hayır'ı seçin.

de.StartGroup=Tastaturbeleuchtung mit Windows starten:
de.StartNow=Direkt nach der Anmeldung (am schnellsten)
de.StartDelay=30 Sekunden nach der Anmeldung
de.StartOff=Aus – ich starte es selbst
de.ShortcutsGroup=Verknüpfungen:
de.DesktopIcon=Desktopverknüpfung erstellen
de.UpdatesGroup=Updates:
de.Updates=Nach App-Updates suchen (beim Start und einmal täglich; nichts wird ohne Ihren Klick installiert)
de.Launch=Claymore II Control starten
de.OpenRgbPage=OpenRGB-Downloadseite öffnen
de.GitHubPage=Projektseite von Claymore II Control auf GitHub öffnen
de.Installed=Claymore II Control wurde installiert, die Tastaturbeleuchtung ist aktiv.
de.RgbFound=OpenRGB wurde auf diesem PC gefunden. Um die Tastatur mit Ihrer übrigen RGB-Beleuchtung zu synchronisieren, wählen Sie in Claymore II Control unter Beleuchtung „OpenRGB“.
de.RgbMissing=Optional: Installieren Sie OpenRGB (kostenlos), um die Tastatur mit Ihrer übrigen RGB-Beleuchtung wie Lüftern, Arbeitsspeicher und Mainboard zu synchronisieren.
de.WakeHint=Empfohlen: Damit die Tastatur nach dem Energiesparmodus reagiert, öffnen Sie den Geräte-Manager, gehen Sie zu „Tastaturen“ und aktivieren Sie für jedes HID-Tastaturgerät der Claymore II unter „Energieverwaltung“ die Option „Gerät kann den Computer aus dem Ruhezustand aktivieren“.
de.DeleteData=Auch Ihre Einstellungen, Profile, Voreinstellungen und Makros löschen?
de.KeepData=Wählen Sie „Nein“, um sie für eine spätere Installation zu behalten.

fr.StartGroup=Démarrer l'éclairage du clavier avec Windows :
fr.StartNow=Dès que je me connecte (le plus rapide)
fr.StartDelay=30 secondes après ma connexion
fr.StartOff=Désactivé — je le lance moi-même
fr.ShortcutsGroup=Raccourcis :
fr.DesktopIcon=Créer un raccourci sur le Bureau
fr.UpdatesGroup=Mises à jour :
fr.Updates=Rechercher les mises à jour de l'application (au démarrage et une fois par jour ; rien ne s'installe sans votre clic)
fr.Launch=Lancer Claymore II Control
fr.OpenRgbPage=Ouvrir la page de téléchargement d'OpenRGB
fr.GitHubPage=Ouvrir la page du projet Claymore II Control sur GitHub
fr.Installed=Claymore II Control est installé et l'éclairage du clavier est actif.
fr.RgbFound=OpenRGB a été trouvé sur ce PC. Pour synchroniser le clavier avec le reste de votre éclairage RVB, choisissez OpenRGB sous Éclairage dans Claymore II Control.
fr.RgbMissing=Facultatif : installez OpenRGB (gratuit) pour synchroniser le clavier avec le reste de votre éclairage RVB, comme les ventilateurs, la mémoire et la carte mère.
fr.WakeHint=Recommandé : pour que le clavier réponde après la mise en veille, ouvrez le Gestionnaire de périphériques, allez dans Claviers et, pour chaque Périphérique clavier HID du Claymore II, activez « Autoriser ce périphérique à sortir l'ordinateur du mode veille » sous Gestion de l'alimentation.
fr.DeleteData=Supprimer aussi vos paramètres, profils, préréglages et macros ?
fr.KeepData=Choisissez Non pour les garder pour une installation ultérieure.

es.StartGroup=Iniciar la iluminación del teclado con Windows:
es.StartNow=Nada más iniciar sesión (lo más rápido)
es.StartDelay=30 segundos después de iniciar sesión
es.StartOff=Desactivado: lo inicio yo
es.ShortcutsGroup=Accesos directos:
es.DesktopIcon=Crear un acceso directo en el escritorio
es.UpdatesGroup=Actualizaciones:
es.Updates=Buscar actualizaciones de la aplicación (al iniciar y una vez al día; no se instala nada sin tu clic)
es.Launch=Abrir Claymore II Control
es.OpenRgbPage=Abrir la página de descarga de OpenRGB
es.GitHubPage=Abrir la página del proyecto Claymore II Control en GitHub
es.Installed=Claymore II Control se ha instalado y la iluminación del teclado está activa.
es.RgbFound=Se encontró OpenRGB en este PC. Para sincronizar el teclado con el resto de tu iluminación RGB, elige OpenRGB en Iluminación en Claymore II Control.
es.RgbMissing=Opcional: instala OpenRGB (gratis) para sincronizar el teclado con el resto de tu iluminación RGB, como ventiladores, memoria y placa base.
es.WakeHint=Recomendado: para que el teclado responda tras la suspensión, abre el Administrador de dispositivos, ve a Teclados y, en cada Dispositivo de teclado HID del Claymore II, activa «Permitir que este dispositivo reactive el equipo» en Administración de energía.
es.DeleteData=¿Eliminar también tu configuración, perfiles, ajustes predefinidos y macros?
es.KeepData=Elige No para conservarlos para una instalación posterior.

ptbr.StartGroup=Iniciar a iluminação do teclado com o Windows:
ptbr.StartNow=Logo depois de entrar (mais rápido)
ptbr.StartDelay=30 segundos depois de entrar
ptbr.StartOff=Desligado — eu inicio sozinho
ptbr.ShortcutsGroup=Atalhos:
ptbr.DesktopIcon=Criar um atalho na área de trabalho
ptbr.UpdatesGroup=Atualizações:
ptbr.Updates=Procurar atualizações do app (ao iniciar e uma vez por dia; nada é instalado sem o seu clique)
ptbr.Launch=Abrir o Claymore II Control
ptbr.OpenRgbPage=Abrir a página de download do OpenRGB
ptbr.GitHubPage=Abrir a página do projeto Claymore II Control no GitHub
ptbr.Installed=O Claymore II Control foi instalado e a iluminação do teclado está ativa.
ptbr.RgbFound=O OpenRGB foi encontrado neste PC. Para sincronizar o teclado com o resto da sua iluminação RGB, escolha OpenRGB em Iluminação no Claymore II Control.
ptbr.RgbMissing=Opcional: instale o OpenRGB (gratuito) para sincronizar o teclado com o resto da sua iluminação RGB, como ventoinhas, memória e placa-mãe.
ptbr.WakeHint=Recomendado: para o teclado responder depois da suspensão, abra o Gerenciador de Dispositivos, vá em Teclados e, em cada Dispositivo de teclado HID do Claymore II, ative "Permitir que este dispositivo acorde o computador" em Gerenciamento de Energia.
ptbr.DeleteData=Excluir também suas configurações, perfis, predefinições e macros?
ptbr.KeepData=Escolha Não para mantê-los para uma instalação futura.

ru.StartGroup=Запускать подсветку клавиатуры вместе с Windows:
ru.StartNow=Сразу после входа (быстрее всего)
ru.StartDelay=Через 30 секунд после входа
ru.StartOff=Выкл. — запущу сам
ru.ShortcutsGroup=Ярлыки:
ru.DesktopIcon=Создать ярлык на рабочем столе
ru.UpdatesGroup=Обновления:
ru.Updates=Проверять обновления приложения (при запуске и раз в день; без вашего щелчка ничего не устанавливается)
ru.Launch=Запустить Claymore II Control
ru.OpenRgbPage=Открыть страницу загрузки OpenRGB
ru.GitHubPage=Открыть страницу проекта Claymore II Control на GitHub
ru.Installed=Claymore II Control установлен, подсветка клавиатуры работает.
ru.RgbFound=На этом ПК найден OpenRGB. Чтобы синхронизировать клавиатуру с остальной RGB-подсветкой, выберите OpenRGB в разделе «Подсветка» в Claymore II Control.
ru.RgbMissing=Необязательно: установите OpenRGB (бесплатно), чтобы синхронизировать клавиатуру с остальной RGB-подсветкой — вентиляторами, памятью и материнской платой.
ru.WakeHint=Рекомендуется: чтобы клавиатура отвечала после сна, откройте Диспетчер устройств, разверните «Клавиатуры» и для каждого «HID-клавиатура» Claymore II включите «Разрешить этому устройству выводить компьютер из ждущего режима» на вкладке «Управление электропитанием».
ru.DeleteData=Удалить также ваши настройки, профили, пресеты и макросы?
ru.KeepData=Выберите «Нет», чтобы сохранить их для следующей установки.

ja.StartGroup=Windows と一緒にキーボードのライティングを開始:
ja.StartNow=サインイン直後 (最速)
ja.StartDelay=サインインの 30 秒後
ja.StartOff=オフ — 自分で起動する
ja.ShortcutsGroup=ショートカット:
ja.DesktopIcon=デスクトップにショートカットを作成する
ja.UpdatesGroup=更新:
ja.Updates=アプリの更新を確認する (起動時と 1 日 1 回。クリックしない限り何もインストールされません)
ja.Launch=Claymore II Control を起動する
ja.OpenRgbPage=OpenRGB のダウンロード ページを開く
ja.GitHubPage=GitHub の Claymore II Control プロジェクト ページを開く
ja.Installed=Claymore II Control がインストールされ、キーボードのライティングが有効になりました。
ja.RgbFound=この PC で OpenRGB が見つかりました。キーボードを他の RGB ライティングと同期するには、Claymore II Control の [ライティング] で OpenRGB を選びます。
ja.RgbMissing=オプション: OpenRGB (無料) をインストールすると、キーボードをファン、メモリ、マザーボードなど他の RGB ライティングと同期できます。
ja.WakeHint=推奨: スリープ後にキーボードが反応するように、デバイス マネージャーを開き、[キーボード] で Claymore II の各 HID キーボード デバイスについて [電源の管理] の「このデバイスで、コンピューターのスタンバイ状態を解除できるようにする」をオンにしてください。
ja.DeleteData=設定、プロファイル、プリセット、マクロも削除しますか?
ja.KeepData=後でインストールするときのために残す場合は [いいえ] を選びます。

ko.StartGroup=Windows와 함께 키보드 조명 시작:
ko.StartNow=로그인 직후 (가장 빠름)
ko.StartDelay=로그인 30초 후
ko.StartOff=끔 — 직접 시작
ko.ShortcutsGroup=바로 가기:
ko.DesktopIcon=바탕 화면 바로 가기 만들기
ko.UpdatesGroup=업데이트:
ko.Updates=앱 업데이트 확인 (시작할 때와 하루에 한 번, 클릭하지 않으면 아무것도 설치되지 않음)
ko.Launch=Claymore II Control 실행
ko.OpenRgbPage=OpenRGB 다운로드 페이지 열기
ko.GitHubPage=GitHub에서 Claymore II Control 프로젝트 페이지 열기
ko.Installed=Claymore II Control이 설치되었고 키보드 조명이 켜져 있습니다.
ko.RgbFound=이 PC에서 OpenRGB를 찾았습니다. 키보드를 다른 RGB 조명과 동기화하려면 Claymore II Control의 조명에서 OpenRGB를 선택하세요.
ko.RgbMissing=선택 사항: OpenRGB(무료)를 설치하면 키보드를 팬, 메모리, 메인보드 등 다른 RGB 조명과 동기화할 수 있습니다.
ko.WakeHint=권장: 절전 후 키보드가 반응하도록 장치 관리자를 열고 키보드에서 Claymore II의 각 HID 키보드 장치에 대해 전원 관리의 "이 장치를 사용하여 컴퓨터의 대기 모드를 종료할 수 있음"을 켜세요.
ko.DeleteData=설정, 프로필, 프리셋, 매크로도 삭제할까요?
ko.KeepData=나중에 설치할 때 쓰려면 아니요를 선택하세요.

pl.StartGroup=Uruchamiaj podświetlenie klawiatury razem z Windows:
pl.StartNow=Zaraz po zalogowaniu (najszybciej)
pl.StartDelay=30 sekund po zalogowaniu
pl.StartOff=Wyłączone — uruchamiam sam
pl.ShortcutsGroup=Skróty:
pl.DesktopIcon=Utwórz skrót na pulpicie
pl.UpdatesGroup=Aktualizacje:
pl.Updates=Sprawdzaj aktualizacje aplikacji (przy starcie i raz dziennie; nic nie instaluje się bez Twojego kliknięcia)
pl.Launch=Uruchom Claymore II Control
pl.OpenRgbPage=Otwórz stronę pobierania OpenRGB
pl.GitHubPage=Otwórz stronę projektu Claymore II Control w serwisie GitHub
pl.Installed=Claymore II Control został zainstalowany, a podświetlenie klawiatury działa.
pl.RgbFound=Na tym komputerze znaleziono OpenRGB. Aby zsynchronizować klawiaturę z resztą podświetlenia RGB, wybierz OpenRGB w sekcji Podświetlenie w Claymore II Control.
pl.RgbMissing=Opcjonalnie: zainstaluj OpenRGB (bezpłatny), aby zsynchronizować klawiaturę z resztą podświetlenia RGB, np. wentylatorami, pamięcią i płytą główną.
pl.WakeHint=Zalecane: aby klawiatura reagowała po uśpieniu, otwórz Menedżera urządzeń, przejdź do Klawiatury i dla każdego urządzenia „Klawiatura HID” Claymore II włącz „Zezwalaj temu urządzeniu na wznawianie pracy komputera” w zakładce Zarządzanie energią.
pl.DeleteData=Usunąć też Twoje ustawienia, profile, ustawienia wstępne i makra?
pl.KeepData=Wybierz Nie, aby zachować je na potrzeby późniejszej instalacji.

it.StartGroup=Avvia l'illuminazione della tastiera con Windows:
it.StartNow=Subito dopo l'accesso (più veloce)
it.StartDelay=30 secondi dopo l'accesso
it.StartOff=Disattivato — lo avvio io
it.ShortcutsGroup=Collegamenti:
it.DesktopIcon=Crea un collegamento sul desktop
it.UpdatesGroup=Aggiornamenti:
it.Updates=Cerca aggiornamenti dell'app (all'avvio e una volta al giorno; nulla viene installato senza un tuo clic)
it.Launch=Avvia Claymore II Control
it.OpenRgbPage=Apri la pagina di download di OpenRGB
it.GitHubPage=Apri la pagina del progetto Claymore II Control su GitHub
it.Installed=Claymore II Control è stato installato e l'illuminazione della tastiera è attiva.
it.RgbFound=OpenRGB è stato trovato su questo PC. Per sincronizzare la tastiera con il resto dell'illuminazione RGB, scegli OpenRGB in Illuminazione in Claymore II Control.
it.RgbMissing=Facoltativo: installa OpenRGB (gratuito) per sincronizzare la tastiera con il resto dell'illuminazione RGB, come ventole, memoria e scheda madre.
it.WakeHint=Consigliato: perché la tastiera risponda dopo la sospensione, apri Gestione dispositivi, vai su Tastiere e per ogni Dispositivo tastiera HID del Claymore II attiva "Consenti al dispositivo di riattivare il computer" in Risparmio energia.
it.DeleteData=Eliminare anche impostazioni, profili, preimpostazioni e macro?
it.KeepData=Scegli No per conservarli per un'installazione futura.
