# LicenseManager.cs Overview

This document explains what `LicenseManager.cs` does and how it is wired in Unity.

## Purpose

`LicenseManager` is a Unity `MonoBehaviour` that handles product license activation before the player can enter the main menu.

Main responsibilities:

- Read a license key from the UI
- Normalize the key before sending it
- Call the activation API
- Show success or failure popups
- Save a validated license in `PlayerPrefs`
- Skip the activation screen on later launches if a saved license already exists

## Unity References

These fields must be assigned in the Unity Inspector:

- `licenseInputField`
- `popupSuccess`
- `popupFail`
- `popupFailText`
- `mainMenuSceneName`

## Saved Data

The script stores the validated key in `PlayerPrefs` under:

- `HADTHAILICENSE`

## Startup Flow

### `Start()`

When the scene starts, the script:

- Hides the success popup
- Hides the fail popup
- Checks whether `PlayerPrefs` already contains a saved license
- Loads `mainMenuSceneName` immediately if a saved key exists

This means the activation screen is bypassed after one successful activation.

## License Validation Flow

### `OnClickValidateLicense()`

This should be connected to the "Validate License" button.

Flow:

- Read the raw value from `licenseInputField.text`
- Normalize it with `NormalizeLicenseKey()`
- If the result is empty, show a fail popup
- Otherwise start `ActivateLicenseRoutine()`

### `NormalizeLicenseKey(string keyNum)`

This helper:

- Converts the key to uppercase
- Removes all characters except `A-Z` and `0-9`

Example:

- `ab-12 cd` becomes `AB12CD`

## Device Binding

### `GetDeviceUID()`

The script uses:

- `SystemInfo.deviceUniqueIdentifier`

This UID is sent to the API so the license can be tied to the current device.

## API Call

### `ActivateLicenseRoutine(string keyNum)`

This coroutine sends the activation request without freezing the game UI.

Request details:

- Method: `POST`
- URL: `https://ld-api.uat.rtt.in.th/api/license/activate-product?prgVersion=1`
- Form fields:
  - `keyNum`
  - `uid`

If Unity reports a connection or protocol error:

- The script shows a popup saying the app could not connect to the internet

If the request succeeds:

- The response body is read from `downloadHandler.text`
- The message is parsed by `GetLicenseApiMessage()`

## API Response Handling

### `GetLicenseApiMessage(string jsonContent)`

This method uses a regex to extract the value of the `msg` field from the server response.

Handled values:

- `OK`
- `CHANGE_SERIAL`
- Any other value

Behavior:

- `OK`
  Show the success popup and hide the fail popup
- `CHANGE_SERIAL`
  Show the fail popup with a message saying the license is already tied to another machine
- Anything else
  Show the fail popup with no new message text

## Success Path

### `GoToMainMenu()`

This should be connected to the button in the success popup.

Flow:

- Read the current text from the input field
- Normalize the key again
- Save it into `PlayerPrefs`
- Call `PlayerPrefs.Save()`
- Load `mainMenuSceneName`

## Failure Path

### `ShowFailPopup(string message)`

This method:

- Shows `popupFail`
- Updates `popupFailText` only if `message` is not empty
- Hides `popupSuccess`

### `ClosePopupFail()`

This should be connected to the dismiss or retry button in the fail popup.

It only hides `popupFail`.

## Notes and Risks

- The script contains commented-out local test mode code, but it is not active.
- Thai comments inside `LicenseManager.cs` appear to have an encoding issue, but the code logic is still readable.
- If the server response does not contain `msg`, the whole response text is used as the fallback value.
- Generic failure calls `ShowFailPopup("")`, so old popup text may remain visible from a previous error.
- On startup, any saved license automatically unlocks the app without re-checking the server.

## Summary

`LicenseManager.cs` is a simple gatekeeper scene for Unity:

- collect key
- normalize key
- send key and device UID to the API
- show result in popups
- save the approved key locally
- skip activation on the next launch
