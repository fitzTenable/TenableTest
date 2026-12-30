# Translation QA Report

## btn_save — PASS (after retry)
- Source: `Save changes`
- First attempt: `Enregistrer les modifications` (rejected)
  - Reason: Code check failed: Translation is 29 characters; the limit is 20.
- Retry: `Enregistrer` (approved)
  - Reason: "Enregistrer" is the standard, natural French UI label for saving, and omitting "les modifications" is a normal shortening given the 20-character limit, with the meaning preserved.

## err_invalid_email — PASS (first attempt)
- Source: `Please enter a valid email address containing an {domain} placeholder.`
- First attempt: `Veuillez saisir une adresse e-mail valide contenant un espace réservé {domain}.` (approved)
  - Reason: The translation conveys the same meaning as the source, uses the standard French localization term "espace réservé" for placeholder, and reads naturally with the conventional "Veuillez saisir" phrasing.

## msg_welcome — FAIL (after retry)
- Source: `Welcome back, {user_name}!`
- First attempt: `Nous sommes ravis de vous revoir, {user_name} !` (rejected)
  - Reason: Code check failed: Translation is 47 characters; the limit is 40.
- Retry: `Bon retour, {user_name} !` (rejected)
  - Reason: On its own, "Bon retour" is a literal calque that in French primarily means "have a safe trip home" rather than greeting a returning user, and natural options such as "Ravi de vous revoir, {user_name} !" or "Bon retour parmi nous, {user_name} !" would fit the limit.

## btn_cancel — PASS (first attempt)
- Source: `Cancel`
- First attempt: `Annuler` (approved)
  - Reason: "Annuler" is the standard, natural French UI label for "Cancel" and conveys exactly the same meaning.

## btn_OK — PASS (first attempt)
- Source: `OK - remove`
- First attempt: `OK - supprimer` (approved)
  - Reason: "Supprimer" accurately conveys "remove" and is the standard French UI term, while "OK" is commonly used as is, so the label reads naturally and keeps the source meaning.
