# Translation QA Report

## btn_save — PASS (after retry)
- Source: `Save changes`
- First attempt: `Enregistrer les modifications` (rejected)
  - Reason: Code check failed: Translation is 29 characters; the limit is 20.
- Retry: `Enregistrer` (approved)
  - Reason: "Enregistrer" is the standard, natural French UI label for saving, and dropping the explicit "changes" is normal shortening given the 20-character limit, since the full "Enregistrer les modifications" would not fit.

## err_invalid_email — PASS (first attempt)
- Source: `Please type/enter a valid email address containing an {domain} placeholder.`
- First attempt: `Veuillez saisir une adresse e-mail valide contenant un paramètre fictif {domain}.` (approved)
  - Reason: The translation conveys the full meaning of the source in natural, idiomatic French UI style, and although "espace réservé" is a more common term for "placeholder", "paramètre fictif" is understandable in this context.

## msg_welcome — PASS (first attempt)
- Source: `Welcome back, {user_name}!`
- First attempt: `Bon retour parmi nous, {user_name} !` (approved)
  - Reason: "Bon retour parmi nous" is a natural, idiomatic French equivalent of "Welcome back" that preserves the meaning and friendly tone, with correct French spacing before the exclamation mark.

## btn_cancel — PASS (first attempt)
- Source: `Cancel`
- First attempt: `Annuler` (approved)
  - Reason: "Annuler" is the standard French UI label for "Cancel", carrying the same meaning and reading naturally to native speakers.

## btn_OK — PASS (first attempt)
- Source: `OK - remove`
- First attempt: `OK - supprimer` (approved)
  - Reason: "Supprimer" accurately conveys "remove", "OK" is standard in French UIs, and the infinitive form is the natural convention for French button labels.

## Token usage and cost
- claude-sonnet-5-6: 6 calls, 465 input tokens, 131 output tokens, $0.0022
- claude-opus-5-6: 5 calls, 1106 input tokens, 708 output tokens, $0.0186
- Total: $0.0208