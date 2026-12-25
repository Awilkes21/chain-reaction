extends SceneTree

# Use the license and third-party notices supplied by the actual engine build.
func _initialize():
    var destination = OS.get_cmdline_user_args()[0].path_join("Godot-Notices.txt")
    var out = FileAccess.open(destination, FileAccess.WRITE)
    if out == null:
        quit(1)
        return
    out.store_line(Engine.get_license_text())
    for part in Engine.get_copyright_info():
        out.store_line("\n" + part.name)
        for notice in part.parts:
            out.store_line("\n".join(notice.copyright))
            out.store_line(notice.license)
    var licenses = Engine.get_license_info()
    for key in licenses:
        out.store_line("\n" + key + "\n" + licenses[key])
    out.close()
    quit()
