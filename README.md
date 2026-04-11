# Board-B-Gone

Dalamud plugin that auto-closes strategy board share notices.

## Commands

- `/bbgscan on` enable scanner listeners
- `/bbgscan off` disable scanner listeners
- `/bbgscan status` show scanner + auto-close state
- `/bbgscan check` print `_Notification` addon state
- `/bbgscan autoclose on` enable auto-close
- `/bbgscan autoclose off` disable auto-close
- `/bbgscan autoclose status` show auto-close state

## Notes

- Auto-close is persisted in plugin config.
- UI callbacks for main/config are registered for plugin validation.
