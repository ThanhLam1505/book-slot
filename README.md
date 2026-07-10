# BookSlot Manager

Windows desktop app for managing booked slots.

## Run

Open `publish/BookSlotManager.exe`.

Keep these files in the same folder:

- `BookSlotManager.exe`
- `BookSlotManager.dll`
- `BookSlotManager.runtimeconfig.json`

Runtime data is saved locally as `bookslots.json` and is not committed.

## Build

Run:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```
