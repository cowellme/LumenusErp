"""Run with Playwright and Chromium against a disposable studio on localhost:18089."""
from datetime import datetime, timedelta, timezone
from secrets import token_hex

from playwright.sync_api import sync_playwright

BASE = "http://127.0.0.1:18089/english/"
run = token_hex(6)


def click(page, label):
    page.get_by_role("button", name=label, exact=True).click()


def register(browser, role):
    page = browser.new_page()
    page.set_default_timeout(10000)
    page.route("https://**/*", lambda route: route.abort())
    page.goto(BASE + "login?role=" + role + "&mode=register")
    page.locator('[name="Input.Email"]').fill(f"{role}{run}@example.org")
    page.locator('[name="Input.Password"]').fill(token_hex(16) + "Aa1!")
    click(page, "Создать аккаунт")
    page.wait_for_url(BASE + "home")
    page.locator("main h1").first.wait_for()
    return page


with sync_playwright() as pw:
    browser = pw.chromium.launch()
    student = register(browser, "student")
    teacher = register(browser, "teacher")
    teacher.goto(BASE + "students")
    click(teacher, "Добавить ученика")
    teacher.get_by_placeholder("student@example.com").fill(f"student{run}@example.org")
    click(teacher, "Добавить")
    teacher.get_by_text("Ученик добавлен.").wait_for()
    print("Accounts linked")

    student.goto(BASE + "vocabulary")
    click(student, "Добавить слово")
    student.get_by_placeholder("look forward to", exact=True).fill("spring")
    student.get_by_placeholder("с нетерпением ждать").fill("весна")
    click(student, "Добавить")
    student.get_by_text("spring — весна").first.wait_for()
    student.goto(BASE + "practice")
    student.get_by_placeholder("Напиши, что услышал").fill("SPRING")
    click(student, "Проверить")
    student.get_by_text("Верно!", exact=True).wait_for()
    student.reload()
    student.get_by_text("За всё время правильно 1 из 1").wait_for()
    student.goto(BASE + "vocabulary")
    click(student, "Карточки")
    click(student, "Знаю")
    student.get_by_text("Колода пройдена").wait_for()
    student.reload()
    student.get_by_text("Выучено · 1").wait_for()
    print("Dictation and flashcards persisted")

    student.goto(BASE + "materials")
    student.locator(".es-panel").filter(has_text="Past Simple — памятка").get_by_text("Открыть").click()
    url = student.locator("a[download]").evaluate("a => a.href")
    assert "I visited London" in student.request.get(url).text()
    teacher.goto(BASE + "access")
    teacher.get_by_role("switch").nth(1).uncheck()
    teacher.get_by_text("обновлены.").wait_for()
    assert student.request.get(url).status == 404
    assert teacher.request.get(url).status == 200
    print("Material access revoked")

    teacher.goto(BASE + "calendar")
    click(teacher, "Событие")
    teacher.get_by_placeholder("Speaking club").fill("Practice " + run)
    start = datetime.now(timezone.utc) + timedelta(hours=5)
    teacher.locator('input[type=datetime-local]').fill(start.strftime("%Y-%m-%dT%H:%M"))
    click(teacher, "Сохранить")
    teacher.get_by_placeholder("Speaking club").wait_for(state="hidden")
    student.goto(BASE + "profile")
    student.get_by_role("complementary", name="Напоминания").get_by_text("Practice " + run).wait_for()
    student.get_by_label("Напоминания в кабинете").uncheck()
    click(student, "Сохранить")
    student.get_by_text("Профиль сохранён.").wait_for()
    student.reload()
    student.get_by_label("Напоминания в кабинете").wait_for()
    assert student.get_by_role("complementary", name="Напоминания").count() == 0
    print("Reminder delivered and disabled")

    student.goto(BASE + "homework")
    click(student, "Выполнить задание")
    student.get_by_placeholder("Last weekend I…").fill("I visited London last weekend.")
    click(student, "Отправить на проверку")
    student.get_by_text("Работа отправлена преподавателю.").wait_for()
    teacher.goto(BASE + "review")
    click(teacher, "Проверить")
    teacher.locator("input[type=number]").fill("94")
    teacher.get_by_placeholder("Что получилось, что стоит повторить").fill("Great work!")
    click(teacher, "Отправить отзыв")
    teacher.get_by_text("Отзыв отправлен ученику.").wait_for()
    student.reload()
    student.get_by_text("Оценка: 94/100").wait_for()
    student.get_by_text("Great work!").wait_for()
    print("Homework graded")

    student.goto(BASE + "messages")
    student.get_by_placeholder("Сообщение").fill("Hello " + run)
    click(student, "Отправить")
    student.get_by_text("Hello " + run).first.wait_for()
    teacher.goto(BASE + "messages")
    teacher.locator(".es-chat__contact").first.click()
    teacher.locator("main").get_by_text("Hello " + run).last.wait_for()
    print("Message delivered")

    student.goto(BASE + "tests")
    student.locator('main a[href^="english/tests/"]').first.click()
    for index in range(5):
        student.locator(".es-option").first.click()
        click(student, "Проверить")
        click(student, "Следующий вопрос" if index < 4 else "Посмотреть результат")
    student.get_by_text("XP за практику").wait_for()
    teacher.goto(BASE + "review")
    click(teacher, "Результаты тестов")
    teacher.get_by_role("button", name="Ответы").wait_for()
    print("Quiz submitted")
    browser.close()
