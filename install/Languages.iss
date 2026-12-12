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
en.NetReady=Microsoft .NET 10 Desktop Runtime, which the app needs, will be downloaded from Microsoft (about %1 MB) and installed. Windows asks for permission once.
en.NetDownload=Downloading Microsoft .NET 10 Desktop Runtime
en.NetInstalling=Installing Microsoft .NET 10 Desktop Runtime… Windows may ask for permission.
en.NetFailed=Claymore II Control needs Microsoft .NET 10 Desktop Runtime, and it could not be installed (%1).%n%nInstall it from https://dotnet.microsoft.com/download/dotnet/10.0 and run this Setup again.
en.OldAllUsers=An older copy of Claymore II Control is installed for all users of this PC. Uninstall it first (Settings > Apps > Installed apps; Windows asks for admin rights), then run this Setup again. Your settings stay unless you choose to delete them.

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
tr.NetReady=Uygulamanın ihtiyaç duyduğu Microsoft .NET 10 Desktop Runtime, Microsoft'tan indirilip (yaklaşık %1 MB) kurulacak. Windows bir kez izin isteyecek.
tr.NetDownload=Microsoft .NET 10 Desktop Runtime indiriliyor
tr.NetInstalling=Microsoft .NET 10 Desktop Runtime kuruluyor… Windows izin isteyebilir.
tr.NetFailed=Claymore II Control için Microsoft .NET 10 Desktop Runtime gerekiyor ve kurulamadı (%1).%n%nhttps://dotnet.microsoft.com/download/dotnet/10.0 adresinden kurun ve bu Kurulumu yeniden çalıştırın.
tr.OldAllUsers=Claymore II Control'ün eski bir kopyası bu bilgisayarın tüm kullanıcıları için kurulu. Önce onu kaldırın (Ayarlar > Uygulamalar > Yüklü uygulamalar; Windows yönetici izni ister), sonra bu Kurulumu yeniden çalıştırın. Ayarlarınız, silmeyi seçmediğiniz sürece kalır.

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
de.NetReady=Die Microsoft .NET 10 Desktop Runtime, die die App braucht, wird von Microsoft heruntergeladen (etwa %1 MB) und installiert. Windows fragt einmal nach der Berechtigung.
de.NetDownload=Microsoft .NET 10 Desktop Runtime wird heruntergeladen
de.NetInstalling=Microsoft .NET 10 Desktop Runtime wird installiert … Windows fragt eventuell nach der Berechtigung.
de.NetFailed=Claymore II Control benötigt die Microsoft .NET 10 Desktop Runtime, sie konnte aber nicht installiert werden (%1).%n%nInstallieren Sie sie von https://dotnet.microsoft.com/download/dotnet/10.0 und starten Sie dieses Setup erneut.
de.OldAllUsers=Eine ältere Kopie von Claymore II Control ist für alle Benutzer dieses PCs installiert. Deinstallieren Sie sie zuerst (Einstellungen > Apps > Installierte Apps; Windows fragt nach Administratorrechten) und starten Sie dieses Setup dann erneut. Ihre Einstellungen bleiben erhalten, außer Sie löschen sie.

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
fr.NetReady=Microsoft .NET 10 Desktop Runtime, nécessaire à l'application, sera téléchargé depuis Microsoft (environ %1 Mo) et installé. Windows demandera une autorisation une fois.
fr.NetDownload=Téléchargement de Microsoft .NET 10 Desktop Runtime
fr.NetInstalling=Installation de Microsoft .NET 10 Desktop Runtime… Windows peut demander une autorisation.
fr.NetFailed=Claymore II Control a besoin de Microsoft .NET 10 Desktop Runtime, qui n'a pas pu être installé (%1).%n%nInstallez-le depuis https://dotnet.microsoft.com/download/dotnet/10.0 puis relancez ce programme d'installation.
fr.OldAllUsers=Une ancienne copie de Claymore II Control est installée pour tous les utilisateurs de ce PC. Désinstallez-la d'abord (Paramètres > Applications > Applications installées ; Windows demande des droits d'administrateur), puis relancez ce programme d'installation. Vos paramètres sont conservés, sauf si vous choisissez de les supprimer.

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
es.NetReady=Se descargará de Microsoft (unos %1 MB) e instalará Microsoft .NET 10 Desktop Runtime, que la aplicación necesita. Windows pedirá permiso una vez.
es.NetDownload=Descargando Microsoft .NET 10 Desktop Runtime
es.NetInstalling=Instalando Microsoft .NET 10 Desktop Runtime… Windows puede pedir permiso.
es.NetFailed=Claymore II Control necesita Microsoft .NET 10 Desktop Runtime y no se pudo instalar (%1).%n%nInstálalo desde https://dotnet.microsoft.com/download/dotnet/10.0 y vuelve a ejecutar este instalador.
es.OldAllUsers=Hay una copia antigua de Claymore II Control instalada para todos los usuarios de este PC. Desinstálala primero (Configuración > Aplicaciones > Aplicaciones instaladas; Windows pide permisos de administrador) y vuelve a ejecutar este instalador. Tu configuración se conserva, salvo que elijas borrarla.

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
ptbr.NetReady=O Microsoft .NET 10 Desktop Runtime, de que o aplicativo precisa, será baixado da Microsoft (cerca de %1 MB) e instalado. O Windows pedirá permissão uma vez.
ptbr.NetDownload=Baixando o Microsoft .NET 10 Desktop Runtime
ptbr.NetInstalling=Instalando o Microsoft .NET 10 Desktop Runtime… O Windows pode pedir permissão.
ptbr.NetFailed=O Claymore II Control precisa do Microsoft .NET 10 Desktop Runtime, e não foi possível instalá-lo (%1).%n%nInstale-o em https://dotnet.microsoft.com/download/dotnet/10.0 e execute este instalador de novo.
ptbr.OldAllUsers=Uma cópia antiga do Claymore II Control está instalada para todos os usuários deste PC. Desinstale-a primeiro (Configurações > Aplicativos > Aplicativos instalados; o Windows pede direitos de administrador) e execute este instalador de novo. Suas configurações são mantidas, a menos que você escolha apagá-las.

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
ru.NetReady=Нужная приложению среда Microsoft .NET 10 Desktop Runtime будет загружена с сайта Microsoft (около %1 МБ) и установлена. Windows один раз запросит разрешение.
ru.NetDownload=Загрузка Microsoft .NET 10 Desktop Runtime
ru.NetInstalling=Установка Microsoft .NET 10 Desktop Runtime… Windows может запросить разрешение.
ru.NetFailed=Для Claymore II Control нужна среда Microsoft .NET 10 Desktop Runtime, но её не удалось установить (%1).%n%nУстановите её с https://dotnet.microsoft.com/download/dotnet/10.0 и запустите эту программу установки снова.
ru.OldAllUsers=Старая копия Claymore II Control установлена для всех пользователей этого ПК. Сначала удалите её (Параметры > Приложения > Установленные приложения; Windows запросит права администратора), затем снова запустите эту программу установки. Ваши настройки сохранятся, если вы не решите их удалить.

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
ja.NetReady=アプリに必要な Microsoft .NET 10 Desktop Runtime を Microsoft からダウンロード (約 %1 MB) してインストールします。Windows が一度だけ許可を求めます。
ja.NetDownload=Microsoft .NET 10 Desktop Runtime をダウンロードしています
ja.NetInstalling=Microsoft .NET 10 Desktop Runtime をインストールしています… Windows が許可を求める場合があります。
ja.NetFailed=Claymore II Control には Microsoft .NET 10 Desktop Runtime が必要ですが、インストールできませんでした (%1)。%n%nhttps://dotnet.microsoft.com/download/dotnet/10.0 からインストールして、このセットアップをもう一度実行してください。
ja.OldAllUsers=この PC には、すべてのユーザー向けに Claymore II Control の古いコピーがインストールされています。先にそれをアンインストールしてから (設定 > アプリ > インストールされているアプリ。Windows が管理者権限を求めます)、このセットアップをもう一度実行してください。削除を選ばない限り、設定は残ります。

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
ko.NetReady=앱에 필요한 Microsoft .NET 10 Desktop Runtime을 Microsoft에서 다운로드(약 %1MB)하여 설치합니다. Windows가 한 번 권한을 요청합니다.
ko.NetDownload=Microsoft .NET 10 Desktop Runtime 다운로드 중
ko.NetInstalling=Microsoft .NET 10 Desktop Runtime 설치 중… Windows가 권한을 요청할 수 있습니다.
ko.NetFailed=Claymore II Control에는 Microsoft .NET 10 Desktop Runtime이 필요하지만 설치하지 못했습니다(%1).%n%nhttps://dotnet.microsoft.com/download/dotnet/10.0 에서 설치한 다음 이 설치 프로그램을 다시 실행하세요.
ko.OldAllUsers=이 PC에 모든 사용자용으로 이전 Claymore II Control이 설치되어 있습니다. 먼저 제거한 다음(설정 > 앱 > 설치된 앱, Windows가 관리자 권한을 요청합니다) 이 설치 프로그램을 다시 실행하세요. 삭제를 선택하지 않으면 설정은 유지됩니다.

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
pl.NetReady=Potrzebny aplikacji Microsoft .NET 10 Desktop Runtime zostanie pobrany od Microsoftu (około %1 MB) i zainstalowany. Windows raz poprosi o zgodę.
pl.NetDownload=Pobieranie Microsoft .NET 10 Desktop Runtime
pl.NetInstalling=Instalowanie Microsoft .NET 10 Desktop Runtime… Windows może poprosić o zgodę.
pl.NetFailed=Claymore II Control wymaga Microsoft .NET 10 Desktop Runtime, ale nie udało się go zainstalować (%1).%n%nZainstaluj go ze strony https://dotnet.microsoft.com/download/dotnet/10.0 i uruchom ten instalator ponownie.
pl.OldAllUsers=Starsza kopia Claymore II Control jest zainstalowana dla wszystkich użytkowników tego komputera. Najpierw ją odinstaluj (Ustawienia > Aplikacje > Zainstalowane aplikacje; Windows poprosi o uprawnienia administratora), a potem uruchom ten instalator ponownie. Ustawienia zostaną zachowane, chyba że zdecydujesz się je usunąć.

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
it.NetReady=Microsoft .NET 10 Desktop Runtime, necessario all'app, verrà scaricato da Microsoft (circa %1 MB) e installato. Windows chiederà l'autorizzazione una volta.
it.NetDownload=Download di Microsoft .NET 10 Desktop Runtime
it.NetInstalling=Installazione di Microsoft .NET 10 Desktop Runtime… Windows potrebbe chiedere l'autorizzazione.
it.NetFailed=Claymore II Control richiede Microsoft .NET 10 Desktop Runtime, ma non è stato possibile installarlo (%1).%n%nInstallalo da https://dotnet.microsoft.com/download/dotnet/10.0 ed esegui di nuovo questo programma di installazione.
it.OldAllUsers=Una vecchia copia di Claymore II Control è installata per tutti gli utenti di questo PC. Disinstallala prima (Impostazioni > App > App installate; Windows chiede i diritti di amministratore), poi esegui di nuovo questo programma di installazione. Le impostazioni restano, a meno che tu non scelga di eliminarle.
