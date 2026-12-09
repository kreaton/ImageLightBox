"""Writes narration .txt and .srt for both promo videos, timed to the scenes in src/Promo.tsx (beats of the song).

Usage: python scripts/make-narration.py youtube
"""
import json
import os
import sys

out = sys.argv[1] if len(sys.argv) > 1 else 'youtube'
beat = json.load(open(os.path.join(out, '..', 'src', 'beat.json')))
spb = 60 / beat['bpm']


def t(n):
    return round(beat['firstBeat'] + n * spb, 3)


LANDSCAPE = [
    (0, 4, "Image Lightbox."),
    (4, 8, "Thousands of photos. One afternoon."),
    (8, 12, "Look. Decide. Next."),
    (12, 20, "Point it at a folder. Every photo under it shows up, subfolders too."),
    (20, 28, "Forty thumbnails at a glance, or four up close."),
    (28, 36, "Click a photo for its camera, exposure, date and GPS."),
    (36, 44, "Star a folder to keep it. Control D lists your favorites."),
    (44, 54, "Photos in iCloud or OneDrive stay in the cloud. Nothing downloads until you press G."),
    (54, 64, "Every file is checked for duplicates, wrong extensions and dates that don't match."),
    (64, 74, "Same photo twice? K keeps this one and sends its twin to the Recycle Bin."),
    (74, 84, "Blurred. Too dark. Seen it. Delete is one key per photo."),
    (84, 92, "X fixes a wrong extension. T sets the file date to the date taken."),
    (92, 100, "M moves the keepers to their own folder. C copies them."),
    (100, 108, "F2 renames. Right-click for every action and its key."),
    (108, 118, "Enter for full screen. The arrow keys step through, and every key still works."),
    (118, 128, "L shows where it was taken, and the map follows you to the next photo."),
    (128, 134, "Movies show a frame. Enter plays them."),
    (134, 144, "One key for every decision."),
    (144, 150, "Free and open source, under the MIT license."),
    (150, 156, "Image Lightbox. Look. Decide. Next."),
    (156, 166, "Download it free from GitHub. The link is in the description."),
]

SHORT = [
    (0, 5, "Image Lightbox. Thousands of photos. One afternoon."),
    (5, 9, "Look. Decide. Next."),
    (9, 17, "Point it at a folder, and every photo under it shows up."),
    (17, 25, "It finds duplicates, wrong extensions and dates that don't match."),
    (25, 33, "Same photo twice? K keeps one and bins the other."),
    (33, 41, "Blurred. Too dark. Delete is one key per photo."),
    (41, 49, "X fixes the extension. T fixes the date."),
    (49, 57, "Enter for full screen, and the arrow keys step through."),
    (57, 64, "iCloud and OneDrive photos stay in the cloud."),
    (64, 74, "Free and open source. The link is in the description."),
]


def stamp(s, srt):
    h, rem = divmod(s, 3600)
    m, sec = divmod(rem, 60)
    if srt:
        return f"{int(h):02}:{int(m):02}:{int(sec):02},{int(round((sec % 1) * 1000)):03}"
    return f"{int(m):02}:{int(sec):02}"


# A second line under the first subtitle, in each language. It is only in the .srt, never in the .txt the voice reads.
AI_NOTE = {
    'en': "[Text generated with AI]",
    'da': "[Tekst genereret med AI]",
    'de': "[Text mit KI generiert]",
    'fr': "[Texte généré par IA]",
    'pl': "[Tekst wygenerowany przez AI]",
    'es': "[Texto generado con IA]",
    'pt': "[Texto gerado com IA]",
    'ja': "[AIで生成されたテキスト]",
    'id': "[Teks dibuat dengan AI]",
}


def subtitle(text, i, lang):
    return text + "\n" + AI_NOTE[lang] if i == 1 else text


def write(name, scenes):
    txt, srt = [], []
    for i, (a, b, text) in enumerate(scenes, 1):
        start = (0.3 if a == 0 else t(a) + 0.3)
        words = len(text.split())
        end = min(t(b) - 0.25, start + words / 2.5 + 0.8)
        assert words / 2.6 < t(b) - start, f"too long for its scene: {text}"
        txt.append(f"{i:02}\t{stamp(start, False)}\t{text}")
        srt.append(f"{i}\n{stamp(start, True)} --> {stamp(end, True)}\n{subtitle(text, i, 'en')}\n")
    open(os.path.join(out, name + '.txt'), 'w', encoding='utf-8').write('\n'.join(txt) + '\n')
    open(os.path.join(out, name + '.srt'), 'w', encoding='utf-8').write('\n'.join(srt))


# Translations of the landscape narration, one line per scene in the same order. Key names stay as the keyboard
# of that language prints them (Strg and Entf in German, Entrée and Suppr in French, Intro and Supr in Spanish).
# Portuguese is Brazilian.
TRANSLATIONS = {
    'da': [
        "Image Lightbox.",
        "Tusindvis af billeder. Én eftermiddag.",
        "Se. Beslut. Næste.",
        "Peg den på en mappe. Alle billeder i den kommer frem, også i undermapperne.",
        "Fyrre miniaturer på én gang, eller fire helt tæt på.",
        "Klik på et billede for at se kamera, eksponering, dato og GPS.",
        "Sæt en stjerne ved en mappe for at gemme den. Control D viser dine favoritter.",
        "Billeder i iCloud eller OneDrive bliver i skyen. Intet hentes, før du trykker G.",
        "Hver fil bliver tjekket for dubletter, forkerte filendelser og datoer, der ikke passer.",
        "Samme billede to gange? K beholder dette og sender tvillingen i papirkurven.",
        "Sløret. For mørkt. Set før. Delete er én tast pr. billede.",
        "X retter en forkert filendelse. T sætter filens dato til optagelsesdatoen.",
        "M flytter de gode over i deres egen mappe. C kopierer dem.",
        "F2 omdøber. Højreklik for alle handlinger og deres taster.",
        "Enter giver fuld skærm. Piletasterne bladrer, og alle taster virker stadig.",
        "L viser, hvor billedet er taget, og kortet følger med til det næste.",
        "Film viser et billede fra filmen. Enter afspiller dem.",
        "Én tast for hver beslutning.",
        "Gratis og open source, under MIT-licensen.",
        "Image Lightbox. Se. Beslut. Næste.",
        "Hent den gratis på GitHub. Linket står i beskrivelsen.",
    ],
    'de': [
        "Image Lightbox.",
        "Tausende Fotos. Ein Nachmittag.",
        "Ansehen. Entscheiden. Weiter.",
        "Wähle einen Ordner. Jedes Foto darin erscheint, auch aus Unterordnern.",
        "Vierzig Vorschaubilder auf einen Blick, oder vier ganz nah.",
        "Ein Klick auf ein Foto zeigt Kamera, Belichtung, Datum und GPS.",
        "Ein Stern merkt sich den Ordner. Strg D zeigt deine Favoriten.",
        "Fotos in iCloud oder OneDrive bleiben in der Cloud. Nichts wird geladen, bis du G drückst.",
        "Jede Datei wird geprüft: Duplikate, falsche Endungen und Daten, die nicht passen.",
        "Zweimal dasselbe Foto? K behält dieses und schickt den Zwilling in den Papierkorb.",
        "Verwackelt. Zu dunkel. Schon gesehen. Entf ist eine Taste pro Foto.",
        "X korrigiert die Endung. T setzt das Dateidatum auf das Aufnahmedatum.",
        "M verschiebt die guten in einen eigenen Ordner. C kopiert sie.",
        "F2 benennt um. Ein Rechtsklick zeigt jede Aktion mit ihrer Taste.",
        "Enter für Vollbild. Die Pfeiltasten blättern weiter, und jede Taste funktioniert.",
        "L zeigt, wo das Foto entstand, und die Karte folgt dir zum nächsten.",
        "Videos zeigen ein Bild aus dem Film. Enter spielt sie ab.",
        "Eine Taste für jede Entscheidung.",
        "Kostenlos und Open Source, unter der MIT-Lizenz.",
        "Image Lightbox. Ansehen. Entscheiden. Weiter.",
        "Kostenlos auf GitHub. Der Link steht in der Beschreibung.",
    ],
    'fr': [
        "Image Lightbox.",
        "Des milliers de photos. Un après-midi.",
        "Regarder. Décider. Suivante.",
        "Choisissez un dossier. Toutes ses photos apparaissent, sous-dossiers compris.",
        "Quarante miniatures d'un coup d'œil, ou quatre en gros plan.",
        "Cliquez sur une photo pour voir l'appareil, l'exposition, la date et le GPS.",
        "Une étoile ajoute le dossier aux favoris. Contrôle D les affiche.",
        "Les photos iCloud ou OneDrive restent dans le cloud. Rien n'est téléchargé avant la touche G.",
        "Chaque fichier est vérifié : doublons, mauvaises extensions et dates incohérentes.",
        "La même photo deux fois ? K garde celle-ci et envoie son double à la corbeille.",
        "Floue. Trop sombre. Déjà vue. Suppr, une touche par photo.",
        "X corrige l'extension. T règle la date du fichier sur la prise de vue.",
        "M déplace les meilleures dans leur propre dossier. C les copie.",
        "F2 renomme. Un clic droit montre chaque action et sa touche.",
        "Entrée pour le plein écran. Les flèches font défiler, et chaque touche fonctionne.",
        "L montre où la photo a été prise, et la carte vous suit à la suivante.",
        "Les vidéos montrent une image du film. Entrée les lance.",
        "Une touche pour chaque décision.",
        "Gratuit et open source, sous licence MIT.",
        "Image Lightbox. Regarder. Décider. Suivante.",
        "Téléchargez-le gratuitement sur GitHub. Le lien est dans la description.",
    ],
    'pl': [
        "Image Lightbox.",
        "Tysiące zdjęć. Jedno popołudnie.",
        "Patrz. Decyduj. Dalej.",
        "Wskaż folder. Pojawi się każde zdjęcie, także z podfolderów.",
        "Czterdzieści miniatur naraz albo cztery z bliska.",
        "Kliknij zdjęcie, by zobaczyć aparat, ekspozycję, datę i GPS.",
        "Oznacz folder gwiazdką, by go zapamiętać. Ctrl D pokazuje ulubione.",
        "Zdjęcia w iCloud lub OneDrive zostają w chmurze. Nic się nie pobiera, dopóki nie naciśniesz G.",
        "Każdy plik jest sprawdzany pod kątem duplikatów, złych rozszerzeń i niezgodnych dat.",
        "To samo zdjęcie dwa razy? K zachowuje to i wysyła bliźniaka do Kosza.",
        "Rozmazane. Za ciemne. Już było. Delete to jeden klawisz na zdjęcie.",
        "X poprawia złe rozszerzenie. T ustawia datę pliku na datę zdjęcia.",
        "M przenosi najlepsze do osobnego folderu. C je kopiuje.",
        "F2 zmienia nazwę. Prawy przycisk pokazuje każdą akcję i jej klawisz.",
        "Enter włącza pełny ekran. Strzałki przewijają, a każdy klawisz nadal działa.",
        "L pokazuje, gdzie zrobiono zdjęcie, a mapa podąża za tobą do następnego.",
        "Filmy pokazują jedną klatkę. Enter je odtwarza.",
        "Jeden klawisz na każdą decyzję.",
        "Darmowy i open source, na licencji MIT.",
        "Image Lightbox. Patrz. Decyduj. Dalej.",
        "Pobierz go za darmo z GitHuba. Link jest w opisie.",
    ],
    'es': [
        "Image Lightbox.",
        "Miles de fotos. Una tarde.",
        "Mira. Decide. Siguiente.",
        "Elige una carpeta. Aparecen todas sus fotos, también las de las subcarpetas.",
        "Cuarenta miniaturas de un vistazo, o cuatro de cerca.",
        "Haz clic en una foto para ver la cámara, la exposición, la fecha y el GPS.",
        "Marca una carpeta con una estrella. Ctrl D muestra tus favoritas.",
        "Las fotos de iCloud o OneDrive se quedan en la nube. No se descarga nada hasta que pulses G.",
        "Se revisa cada archivo en busca de duplicados, extensiones incorrectas y fechas que no cuadran.",
        "¿La misma foto dos veces? K conserva esta y envía su gemela a la Papelera de reciclaje.",
        "Movida. Muy oscura. Ya vista. Supr es una tecla por foto.",
        "X corrige la extensión. T pone la fecha de la toma como fecha del archivo.",
        "M mueve las buenas a su propia carpeta. C las copia.",
        "F2 cambia el nombre. Clic derecho para ver cada acción y su tecla.",
        "Intro para pantalla completa. Las flechas avanzan, y todas las teclas siguen funcionando.",
        "L muestra dónde se tomó, y el mapa te sigue a la siguiente foto.",
        "Los vídeos muestran un fotograma. Intro los reproduce.",
        "Una tecla para cada decisión.",
        "Gratis y de código abierto, con licencia MIT.",
        "Image Lightbox. Mira. Decide. Siguiente.",
        "Descárgalo gratis desde GitHub. El enlace está en la descripción.",
    ],
    'pt': [
        "Image Lightbox.",
        "Milhares de fotos. Uma tarde.",
        "Olhe. Decida. Próxima.",
        "Escolha uma pasta. Todas as fotos dela aparecem, inclusive das subpastas.",
        "Quarenta miniaturas de uma vez, ou quatro de perto.",
        "Clique numa foto para ver câmera, exposição, data e GPS.",
        "Marque uma pasta com estrela para guardá-la. Ctrl D mostra seus favoritos.",
        "Fotos no iCloud ou OneDrive ficam na nuvem. Nada é baixado até você apertar G.",
        "Cada arquivo é verificado: duplicatas, extensões erradas e datas que não batem.",
        "A mesma foto duas vezes? K fica com esta e manda a gêmea para a Lixeira.",
        "Tremida. Escura demais. Já vista. Delete é uma tecla por foto.",
        "X corrige uma extensão errada. T ajusta a data do arquivo para a data da foto.",
        "M move as boas para uma pasta própria. C as copia.",
        "F2 renomeia. Clique com o botão direito para ver cada ação e sua tecla.",
        "Enter para tela cheia. As setas avançam, e todas as teclas continuam funcionando.",
        "L mostra onde a foto foi tirada, e o mapa acompanha você até a próxima.",
        "Vídeos mostram um quadro. Enter os reproduz.",
        "Uma tecla para cada decisão.",
        "Gratuito e de código aberto, sob a licença MIT.",
        "Image Lightbox. Olhe. Decida. Próxima.",
        "Baixe grátis no GitHub. O link está na descrição.",
    ],
    'ja': [
        "Image Lightbox.",
        "何千枚もの写真。午後のひとときで。",
        "見る。決める。次へ。",
        "フォルダーを選ぶと、サブフォルダーまで全写真が表示されます。",
        "40枚のサムネイルを一覧で、または4枚を大きく。",
        "写真をクリックすると、カメラ、露出、日付、GPSが表示されます。",
        "フォルダーに星を付けて保存。Ctrl Dでお気に入りを表示。",
        "iCloudやOneDriveの写真はクラウドのまま。Gを押すまでダウンロードしません。",
        "すべてのファイルの重複、間違った拡張子、合わない日付をチェックします。",
        "同じ写真が2枚？Kでこちらを残し、もう一方をごみ箱へ送ります。",
        "ブレている。暗すぎる。もう見た。Deleteキー一つで1枚ずつ。",
        "Xで間違った拡張子を修正。Tでファイルの日付を撮影日に。",
        "Mで残す写真を専用フォルダーへ移動。Cでコピー。",
        "F2で名前を変更。右クリックで全操作とキーを表示。",
        "Enterで全画面表示。矢印キーで次々に表示でき、すべてのキーがそのまま使えます。",
        "Lで撮影場所を表示。次の写真に進むと地図も付いてきます。",
        "動画は1コマを表示し、Enterで再生します。",
        "すべての判断をキー一つで。",
        "無料のオープンソース、MITライセンスです。",
        "Image Lightbox。見る。決める。次へ。",
        "GitHubから無料でダウンロード。リンクは概要欄にあります。",
    ],
    'id': [
        "Image Lightbox.",
        "Ribuan foto. Satu sore.",
        "Lihat. Putuskan. Berikutnya.",
        "Arahkan ke sebuah folder. Semua foto di dalamnya muncul, termasuk subfolder.",
        "Empat puluh thumbnail sekaligus, atau empat dari dekat.",
        "Klik foto untuk melihat kamera, eksposur, tanggal, dan GPS.",
        "Beri bintang untuk menyimpan folder. Ctrl D menampilkan favorit Anda.",
        "Foto di iCloud atau OneDrive tetap di cloud. Tidak ada yang diunduh sampai Anda menekan G.",
        "Setiap file diperiksa: duplikat, ekstensi yang salah, dan tanggal yang tidak cocok.",
        "Foto yang sama dua kali? K menyimpan yang ini dan membuang kembarannya ke Recycle Bin.",
        "Buram. Terlalu gelap. Sudah dilihat. Delete, satu tombol per foto.",
        "X memperbaiki ekstensi. T mengatur tanggal file ke tanggal pemotretan.",
        "M memindahkan foto pilihan ke foldernya sendiri. C menyalinnya.",
        "F2 mengganti nama. Klik kanan untuk setiap tindakan dan tombolnya.",
        "Enter untuk layar penuh. Tombol panah untuk berpindah, dan semua tombol tetap berfungsi.",
        "L menunjukkan lokasi pemotretan, dan peta mengikuti Anda ke foto berikutnya.",
        "Video menampilkan satu bingkai. Enter memutarnya.",
        "Satu tombol untuk setiap keputusan.",
        "Gratis dan open source, dengan lisensi MIT.",
        "Image Lightbox. Lihat. Putuskan. Berikutnya.",
        "Unduh gratis dari GitHub. Tautannya ada di deskripsi.",
    ],
}


too_long = []

# About 15 characters a second is a normal speaking pace in the languages written with the Latin alphabet. Japanese
# packs more into each character, so it gets about half that.
CHARS_PER_SECOND = {'ja': 7.5}


def write_translation(lang, lines):
    assert len(lines) == len(LANDSCAPE), lang
    pace = CHARS_PER_SECOND.get(lang, 15)
    srt = []
    for i, ((a, b, _), text) in enumerate(zip(LANDSCAPE, lines), 1):
        start = 0.3 if a == 0 else t(a) + 0.3
        room = t(b) - 0.25 - start
        if len(text) / pace > room:
            too_long.append(f"{lang} {i}: {len(text) / pace:.1f} s of {room:.1f} s: {text}")
        end = min(t(b) - 0.25, start + len(text) / (pace * 13 / 15) + 0.8)
        srt.append(f"{i}\n{stamp(start, True)} --> {stamp(end, True)}\n{subtitle(text, i, lang)}\n")
    open(os.path.join(out, f'narration-{lang}.srt'), 'w', encoding='utf-8').write('\n'.join(srt))


write('narration', LANDSCAPE)
write('narration-short', SHORT)
for lang, lines in TRANSLATIONS.items():
    write_translation(lang, lines)
if too_long:
    sys.exit('Too long for their scenes:\n' + '\n'.join(too_long))
print('ok')
