# A dinner service at Lotus Grove Colombo

**Pilot setup** ? Use the local sandbox for this rehearsal. RestaurantAI records cash and card payments. A cashier still handles cash and uses the restaurant's terminal for card payments and refunds. Confirm the charge policy and receipt requirements with the operator before live use.

## Before opening

Amaya, the owner, registers the restaurant, adds the Colombo branch and creates Garden Table 1. She prints its QR code and scans it from the actual seat to check the restaurant name, table label, menu and prices. The local demo runs at http://localhost:5188 on the laptop. A customer's phone needs a reachable site address in its QR code. A localhost link on a phone points back to that phone.

The manager groups dishes into categories, sets prices and availability, and checks descriptions, photos, ingredients and allergen information. Only mark allergen data verified after the kitchen confirms it. Configure the welcome deal, expiry, reward catalogue, earning rate, redemption bonus and referral limits. Check messaging preferences, sending hours, quotas, templates and review link. Under **Staff**, the owner can invite waiters and kitchen staff, grant cashier access or assign a manager. Owners and managers can use the register, assign staff, set rates and reward rules, and record refunds. A cashier can open or close the shared restaurant shift and record payments. Waiters take unassigned tables and manage their own tickets. Kitchen staff share the order board.

Under **Cashier**, enter the opening float. A manager can set service and tax percentages under **Manager ? charges and rewards**. Both start at zero. Each applies independently to the discounted subtotal and is rounded to cents. Set an exact reward title and either a percentage or one free dish. Check offer eligibility with the guest, including next-visit restrictions. An offer title alone does not define those conditions. Under **Rewards**, configure the points rate, optional one-time signup credit and redemption bonus. The signup credit defaults to zero.

## One table, two ways to order

**7:00 pm — Arrival.** A waiter seats Maya and offers a choice. “You can scan here to see the menu and order, or I can take your order. Please tell me about any allergies.” Maya scans the code. Garden Table 1 appears beside the restaurant name. She can search, browse categories, filter allergens and ask AI Menu Chat about available dishes. If chat is unavailable she can use the menu. A filter or chat answer cannot confirm kitchen cross-contact risks.

**7:03 pm — Optional membership.** Maya adds vegetable kottu and fresh lime juice. Under the dishes she sees **Join for rewards**. She can continue as a guest or provide her name, Sri Lankan phone number, email and birthday. SMS and email marketing are separate choices. A verification code is required only if the restaurant enables phone verification. Joining before checkout lets the app associate the order with this visit.

The confirmation shows her welcome code, terms and expiry. An existing claim does not create a second welcome gift. A new offer can queue a welcome message subject to channel permission, configuration, suppression and delivery rules. A queued message is not proof of delivery. With no eligible channel, show the code on screen. The sandbox sends no real messages. If enabled, one-time signup points appear on the registration confirmation. Spending points are separate. They are earned only after payment and can trigger a Points Earned message subject to messaging preferences and limits.

**7:05 pm ? Guest ordering.** Maya checks quantities, requests mild spice and submits once. The server checks the table and current menu. A QR order opens a visit if needed. Staff take the unassigned table. The guest follows the ticket number and status on the tracking page. A registration made in the same browser session before checkout can link the ticket automatically.

**Alternative ? Maya orders with her waiter before joining.** Use these steps to rehearse the late-registration case.

1. Kasun opens **Table service**, selects Garden Table 1 and chooses **Seat guests**. A manager can also assign Kasun. For an existing QR order, use **Take table**.
2. Kasun searches by dish name or types the short code displayed beside it and presses Enter. He adds one vegetable kottu and one fresh lime juice, checks the instructions, reads back the order and selects **Send to kitchen**. The kitchen gets one ticket for LKR 1,200. Do not re-enter the same ticket in the kitchen.
3. Maya scans Garden Table 1, selects **Join for rewards**, registers and shows Kasun the eight-character visit code. This is separate from her discount code. She does not need to submit another order.
4. On the correct ticket, Kasun opens **Link a guest for points**, enters the visit code and selects **Check visit code**. He confirms the name, table, dishes and amount with Maya before choosing **Confirm guest and ticket**. A cashier can also do this from **View table**. The link applies to one unpaid ticket. No spending points are posted yet.
5. If Ravi orders separately, give him a separate ticket. His items remain separate for points even if the party pays one bill. A ticket has one points recipient. Paying partly in cash and partly by card does not divide points between guests.
6. For Maya's second waiter-entered ticket, she opens **Visit & reward codes** and selects **Replace code for another ticket**. Replacement invalidates the previous code. Each code lasts 30 minutes, works once and is restricted to that table. Replacement requires the original browser session within four hours and an unclosed visit. A closed table cannot be claimed afterwards.
7. If details do not match, stop before confirming. Never infer identity from a table number. An anonymous guest can still pay without joining. A paid ticket cannot be linked retrospectively from the table code.

## From kitchen to cashier

| Stage | Who acts | Current behaviour |
|---|---|---|
| Placed | Guest | Table and order number identify the ticket. A guest can cancel while it is still placed. |
| Accepted | Kitchen lead | Check stock, instructions and allergy notes. Resolve questions with the waiter. Staff cancellation needs a reason and is restricted by order and payment status. |
| Preparing | Cook | Move the ticket forward. The guest can follow progress. |
| Ready | Kitchen lead | Check every dish against the ticket. The assigned waiter sees an in-app pickup alert. Unacknowledged tickets escalate to managers after two minutes. |
| Served | Waiter or staff | Confirm delivery at the correct table before marking served. Feedback is available from this stage. |
| Paid and completed | Cashier and staff | Confirm funds received. The cashier settles every served or completed ticket on the visit together. Check order history for older unpaid tickets. |

When the alert appears, Kasun opens the table, acknowledges the order, confirms collection and marks it served after delivery. Keep the staff site open. Alerts appear inside the site and are refreshed by live events and polling. If a device goes offline, use the kitchen board and call the waiter. Managers can reassign a table.

## The bill at 7:45 pm

Maya selects **Request bill** on her served QR ticket or asks Kasun to request it under **Table service**. The cashier sees **Bill requested**. This pauses new orders. Reopen ordering to add another round, then request a fresh bill.

At **Cashier**, choose the table, check every linked name and ticket and select one optional reward for a linked ticket. Enter the reward code, choose **Review bill**, check the discount and print the unpaid bill. Changes to the tickets, guest, reward or rates require a fresh preview.

| Example | LKR |
|---|---:|
| Vegetable kottu | 900.00 |
| Fresh lime juice | 300.00 |
| RestaurantAI order total | 1,200.00 |
| Illustrative 10% service charge, only if the restaurant applies it | 120.00 |
| Till total with that charge and no other adjustments | 1,320.00 |

With this example rate, collect LKR 1,320. For a mixed payment, enter LKR 500 cash and confirm LKR 820 by card. Record payment only after both tenders are received. The cashier closes the visit and prints the paid receipt. **Recent receipts** allows reprinting the latest 100 bills. An extra LKR 400 roti ticket would bring the subtotal to LKR 1,600 and the total to LKR 1,760 at the same rate.

At close, compare the opening float plus net cash with the counted drawer. Review card totals and refunds separately. **Shift history** shows the last 14 shifts and any variance. For a full refund, a manager chooses a receipt, enters a reason and records the return against the original tenders. Check the points balance first. The return reverses eligible payment credits and the linked redemption bonus. It is blocked if the reversal would make the points balance negative. Signup points remain. Refunds do not automatically restore a used voucher or retract a referral benefit. The physical refund must be handled separately.

## After the meal

1. **Loyalty.** In this demo one point per LKR 10 gives Maya 120 points. Exchanging 40 for a lime juice code leaves 80. Redeeming it adds the configured five-point bonus, leaving 85. Staff check eligibility and apply configured benefits during bill review. The code cannot be redeemed twice. A manager can void a redemption with a reason, subject to balance checks.
2. **Wallet and referral.** Staff issue a private wallet link showing points and rewards. It can be replaced or revoked. Maya shares her referral link with Ravi. He registers and receives the configured friend offer. Maya receives her next-visit offer after Ravi qualifies by paying or redeeming. Signup alone does not qualify him.
3. **Feedback.** Maya rates the visit and can leave a comment. Staff review feedback and follow up on service problems. An optional public review link leads outside the app. The app does not post a review for the guest.
4. **Return visits.** Where enabled and permitted, scheduled birthday offers, expiry reminders and review invitations bring customers back. Staff can inspect message status, test templates, check delivery failures and respect opt-outs. Test live delivery separately with controlled recipients.
5. **Close of shift.** Compare paid orders and LKR revenue with the till. Investigate unmatched tickets, discounts and charges. Review new and returning guests, consent rates, rewards issued, expired and redeemed, points, referrals, message outcomes and attributed redemptions. Export the date range to CSV. Treat attribution as an association, not proof a message caused a sale.
6. **Administration.** Manage staff invitations, password recovery, customer lookup, data export and anonymisation. Platform administration covers tenants, plans, quotas and suspension. Keep wallet links private, approve the privacy notice, test recovery and rehearse a backup restore before a live shift.

## Pilot acceptance checks

- Scan two real tables on separate phones. Verify that the menu, ticket and tracking page always identify the correct table. Decline signup on one and decline marketing on the other.
- Try a sold-out dish, a cancellation, a lost connection and a second round. Reconcile the kitchen tickets with the till before seating the next party.
- Repeat payment confirmation and redemption. Verify one points credit and one successful redemption. Check a referral both before and after qualification.
- Test two waiter devices and a manager device on a busy shift, with a real printer and a separate payment terminal. Confirm the right device shows the alert, test reassignment, and compare both totals before replacing any existing till.

## Currency rollout

The local sandbox was backed up and its synthetic prices and order amounts were multiplied by 100, with earning rates divided by 100. This is sample pricing, not a foreign exchange rate. Existing points balances were retained. New restaurants default to LKR. The SriLankaCurrency migration changes the database default only. For existing live restaurants, approve menu prices and loyalty rates separately, preserve historic sale currencies and separate reporting by currency before changing a trading restaurant's currency.

## Technical verification

Run scripts/development/test-dining.py with the AI worker virtual environment against the local Docker sandbox. It creates synthetic restaurants and checks signup credit, table isolation, code replacement, anonymous orders, pickup, bill requests, reward validation, charges, simultaneous settlement, revenue, refunds and drawer variance. The original test-sandbox.py covers the simpler payment path and referrals. For deployments, review the DiningService, SignupPoints, RenewVisitCode and CashierAccess migrations after SriLankaCurrency. Reconcile older unassigned orders in Order history. Never attach historical tickets to a new party automatically.
