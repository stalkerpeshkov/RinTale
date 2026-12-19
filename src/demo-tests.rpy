testsuite global:
    before testcase:
        $ _test.timeout = 25.0
        $ _test.transition_timeout = 0.1
        $ preferences.text_cps = 0
        if not screen "main_menu":
            run MainMenu(confirm=False)
        pause 0.5

testcase silence:
    assert screen "main_menu"
    run Start()
    advance until screen "choice"
    click "Проверить пульт"
    advance until "Выключить передатчик"
    click "Выключить передатчик"
    advance until "Завтра придётся начать сначала"
    advance until screen "main_menu"

testcase live:
    assert screen "main_menu"
    run Start()
    advance until screen "choice"
    click "Найти Лиду"
    advance until "Позвонить в студию"
    click "Позвонить в студию"
    advance until "Подключить микрофон"
    click "Подключить микрофон"
    advance until "испытания прошли успешно"
    advance until screen "main_menu"

testcase recording:
    assert screen "main_menu"
    run Start()
    advance until screen "choice"
    click "Найти Лиду"
    advance until "Позвонить в студию"
    click "Позвонить в студию"
    advance until "Изучить запись"
    click "Изучить запись"
    advance until "Поиски продолжаются"
    advance until screen "main_menu"

testcase settings_menu:
    assert screen "main_menu"
    click "Настройки"
    pause 0.8
    assert screen "preferences"
    click "Назад"
    pause 0.8
    assert screen "main_menu"

testcase gallery_menu:
    assert screen "main_menu"
    click "Галерея"
    pause 0.8
    assert screen "gallery"
    click "Назад"
    pause 0.8
    assert screen "main_menu"

testcase pause_menu_flow:
    assert screen "main_menu"
    run Start()
    advance until "В полночь город"
    keysym "game_menu"
    pause 0.8
    assert screen "pause_menu"
    click "Продолжить"
    pause 0.8
    assert not screen "pause_menu"

testcase locked_microphone:
    assert screen "main_menu"
    run Start()
    advance until screen "choice"
    click "Проверить пульт"
    advance until "Позвонить в студию"
    click "Позвонить в студию"
    advance until "Изучить запись"
    assert not "Подключить микрофон"
    click "Изучить запись"
    advance until "Поиски продолжаются"
    advance until screen "main_menu"
