# Fix 9 build errors in cTrader

## Use this file only

**Full trading code (no chart drawing — fewer API errors):**

`grokbot.cs`

Raw copy link:  
https://raw.githubusercontent.com/apinky79/index.html/cursor/tori-break-retest-cbot-0d5c/ctrader-tori-break-retest/grokbot.cs

### Install steps

1. In cTrader **Algo**, open your robot (e.g. **grokbot**).
2. In the file tree, open **every** `.cs` file under that robot.
3. **Delete** any extra template file that still has empty `OnStart` / `OnBar` (keep **one** file only).
4. In the remaining file: **Select all → Paste** the full contents of **`grokbot.cs`** from the link above.
5. Confirm the class line matches your project:

```csharp
public class grokbot : Robot
```

(Rename `grokbot` if your bot uses a different name.)

6. **Build**.

## If you still see 9 × `CS0102` (“already contains a definition”)

cTrader still has **two copies** of the same parameters or methods.

- Remove the **second** `.cs` file from the robot folder, **or**
- In the thin template file, delete **all** `[Parameter]` properties and empty `OnStart`/`OnBar` so only your pasted file remains.

## If you see `ProtectionType` not found

Update **cTrader desktop** to the latest version (5.1+).

## Send exact errors

Copy all lines from the Build tab (CS code + message + line number) and share them for a targeted fix.