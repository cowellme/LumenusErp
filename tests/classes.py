"""Use an isolated studio-check Compose stack on port 18089, with local SMTP capture."""
from datetime import datetime, timedelta, timezone
from secrets import token_hex
from subprocess import check_output
from playwright.sync_api import sync_playwright

base = "http://127.0.0.1:18089/english/"
tag = token_hex(4)
password = token_hex(16) + "Ax1!"


def sql(statement):
    return check_output(["docker", "exec", "studio-check-db-1", "psql", "-U", "lumenus", "-d",
                         "lumenuserp", "-Atc", statement], text=True).strip()


def click(p, name):
    p.get_by_role("button", name=name, exact=True).first.click()


def enter(role, register=True):
    p = browser.new_page()
    p.set_default_timeout(12000)
    p.route("https://**/*", lambda route: route.abort())
    p.goto(base + "login?role=" + role + ("&mode=register" if register else ""))
    p.locator('[name="Input.Email"]').fill(role + tag + "@example.org")
    p.locator('[name="Input.Password"]').fill(password)
    p.locator('button[type=submit]').click()
    p.wait_for_url(base + ("family" if role == "parent" else "home"))
    return p


with sync_playwright() as pw:
    browser = pw.chromium.launch(args=["--use-fake-ui-for-media-stream", "--use-fake-device-for-media-stream"])
    enter("teacher").close()
    student = enter("student")
    teacher_id = sql(f"""SELECT "Id" FROM "AspNetUsers" WHERE "Email"='teacher{tag}@example.org'""")
    student_id = sql(f"""SELECT "Id" FROM "AspNetUsers" WHERE "Email"='student{tag}@example.org'""")
    check_output(["docker", "exec", "studio-check-app-1", "dotnet", "LumenusErp.dll", "--init-studio=" + teacher_id])
    teacher = enter("teacher", False)
    teacher.goto(base + "students")
    click(teacher, "Добавить ученика")
    student_email = "student" + tag + "@example.org"
    teacher.get_by_placeholder("student@example.com").fill(student_email)
    click(teacher, "Добавить")
    teacher.get_by_text("Ученик добавлен.").wait_for()
    student.goto(base + "profile")
    student.get_by_label("Письма о записи").check()
    click(student, "Сохранить")
    student.get_by_text("Профиль сохранён.").wait_for()
    teacher.goto(base + "slots")
    tomorrow = datetime.now(timezone.utc) + timedelta(days=2)
    for hour in (14, 16):
        teacher.locator("input[type=datetime-local]").fill(tomorrow.strftime(f"%Y-%m-%dT{hour}:00"))
        click(teacher, "Открыть запись")
        teacher.get_by_text("Свободно", exact=True).nth(0 if hour == 14 else 1).wait_for()
    click(teacher, "Открыть запись")
    teacher.get_by_text("Это время уже занято.").wait_for()
    student.goto(base + "slots")
    click(student, "Записаться")
    student.get_by_text("Вы записаны").wait_for()
    click(student, "Перенести")
    click(student, "Перенести сюда")
    student.get_by_text("Перенос занятия с").wait_for()
    student.goto(base + "calendar")
    student.get_by_text("Индивидуальное занятие").first.wait_for()
    print("Booking, overlap rejection and transfer OK")

    teacher.goto(base + "admin")
    click(teacher, "Создать аккаунт")
    teacher.locator(".es-modal select").select_option("Parent")
    for field, value in enumerate(["Parent", "parent" + tag + "@example.org", password]):
        teacher.locator(".es-modal input").nth(field).fill(value)
    click(teacher, "Сохранить")
    teacher.get_by_text("Аккаунт создан.").wait_for()
    teacher.locator("summary").click()
    teacher.locator("details select").nth(0).select_option(label="parent" + tag + "@example.org")
    teacher.locator("details select").nth(1).select_option(student_id)
    click(teacher, "Дать доступ")
    teacher.get_by_text("Семейный доступ обновлён.").wait_for()
    parent = enter("parent", False)
    parent.get_by_text("Индивидуальное занятие").first.wait_for()
    parent.goto(base + "admin")
    assert parent.url.endswith("/family")
    click(teacher, "Отозвать доступ")
    teacher.get_by_text("Отозвать доступ").wait_for(state="hidden")
    parent.reload()
    parent.get_by_text("Попросите администратора").wait_for()
    print("Family scope and revocation OK")

    teacher.goto(base + "balance/" + student_id)
    click(teacher, "Добавить абонемент")
    click(teacher, "Сохранить")
    teacher.get_by_text("История обновлена.").wait_for()
    click(teacher, "Отметить занятие")
    click(teacher, "Сохранить")
    teacher.get_by_text("Занятие проведено").wait_for()
    teacher.goto(base + "report")
    row = teacher.locator("tbody tr").filter(has_text=student_email)
    assert row.locator("td").all_inner_texts()[1:] == ["0","8","1","0","0","7"]
    with teacher.expect_download() as downloaded:
        teacher.get_by_text("Скачать CSV").click()
    assert student_email + '";0;8;1;0;0;7' in downloaded.value.path().read_text()
    student.goto(base + "report")
    assert student.url.endswith("/home")
    print("Report totals, CSV and access control OK")

    for p in (teacher, student):
        p.goto(base + "class/" + student_id)
        p.locator("canvas").wait_for()
    teacher.get_by_text("Оба в классе").wait_for()
    box = teacher.locator("canvas").bounding_box()
    teacher.mouse.move(box["x"] + 20, box["y"] + 20)
    teacher.mouse.down()
    teacher.mouse.move(box["x"] + 100, box["y"] + 40, steps=5)
    teacher.mouse.up()
    student.wait_for_function("""() => document.querySelector('canvas').getContext('2d')
        .getImageData(0,0,500,300).data.some(x=>x<200)""")
    for p in (teacher, student):
        click(p, "Включить видеосвязь")
    for p in (teacher, student):
        p.wait_for_function("() => document.querySelectorAll('video')[1].videoWidth > 0")
    click(teacher, "Завершить")
    print("Shared drawing and two-way WebRTC streams OK")
    student.goto(base + "slots")
    click(student, "Отменить")
    click(student, "Подтвердить")
    student.get_by_text("Отмена занятия").wait_for()
    print("Cancellation OK")
    browser.close()
