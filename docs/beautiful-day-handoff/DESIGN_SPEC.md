# Beautiful Day Realty — implementation specification

## 1. Top 5 recommendations
1. Preserve the supplied black-and-silver logo exactly; no recoloring or second script font.
2. Build an editorial, warm neutral site with real South Louisiana photography.
3. Make Karly the face of the brokerage, with Angela and Sarah equally accessible.
4. Build useful local guides rather than duplicating the external property search.
5. Make inquiries simple, personal and accessible; no forced registration or fabricated social proof.

## 2. Brand
Positioning: a locally owned boutique brokerage offering personal guidance through buying, selling and relocating in South Louisiana. Premium service, not a luxury-only price segment. Voice: warm, clear, practical, optimistic, never pushy. Use first person only for agent-approved personal statements.

Taglines: **Every beautiful day begins with home.** (selected); Your next chapter starts here; Rooted here. Here for you; A beautiful day. A new beginning; Beautiful beginnings. Southern roots.

## 3. Design tokens
Black header and footer; ivory content; taupe alternate sections; near-black headings; silver decorative accents on dark backgrounds. No green or gold brand accents. Functional error/success colors only. Use silver neither as body text on ivory nor as the sole field boundary.

```css
:root {
 --black: #000000; --silver: #C8C8C8; --ivory: #F8F5EF; --taupe: #D6CEC3; --charcoal: #292929; --heading: #171717; --muted: #57534E; --white: #FFFFFF; --border: #807970; --error: #A12626; --success: #245B38;
 --font-heading: 'Cormorant Garamond', Georgia, serif; --font-body: 'DM Sans', Arial, sans-serif;
 --text-xs: .875rem; --text-sm: 1rem; --text-base: 1.125rem; --text-lg: 1.25rem; --text-xl: 1.5rem; --text-h3: clamp(1.75rem,3vw,2.25rem); --text-h2: clamp(2.25rem,4vw,3.5rem); --text-h1: clamp(3rem,6vw,5.5rem);
 --space-1: .25rem; --space-2: .5rem; --space-3: .75rem; --space-4: 1rem; --space-6: 1.5rem; --space-8: 2rem; --space-12: 3rem; --space-16: 4rem; --space-24: 6rem;
 --radius-sm: 2px; --radius-md: 6px; --shadow: 0 8px 30px rgb(0 0 0 / .08); --container: 80rem; --reading: 70ch; --gutter: clamp(1rem,4vw,3rem); --section: clamp(3rem,7vw,6rem);
 --bp-tablet: 48rem; --bp-desktop: 64rem; --bp-wide: 90rem;
}
```

| Foreground | Background | Contrast |
|---|---|---:|
| #171717 | #F8F5EF | 16.48:1 |
| #292929 | #F8F5EF | 13.37:1 |
| #57534E | #F8F5EF | 7.01:1 |
| #292929 | #D6CEC3 | 9.34:1 |
| #57534E | #D6CEC3 | 4.90:1 |
| #C8C8C8 | #000000 | 12.55:1 |
| #FFFFFF | #000000 | 21.00:1 |
| #807970 | #FFFFFF | 4.30:1 |
| #A12626 | #F8F5EF | 6.84:1 |
| #245B38 | #F8F5EF | 7.34:1 |

Normal text must meet 4.5:1, large text 3:1, meaningful UI boundaries and focus indicators 3:1 against adjacent colors. Test actual states, including photography overlays; do not assume token compliance guarantees WCAG compliance.

## 4. Fonts
Cormorant Garamond 500–600 for headings, DM Sans 400/500/600/700 for body, navigation and controls. The serif gives editorial elegance without competing with the existing handwritten logo. Self-host licensed WOFF2 files and license notices; use system fallbacks. The CSS assumes variable font files; verify actual axes or change declarations to static weights. No remote font calls.

## 5. Sitemap

| URL | Page |
|---|---|
| `/` | Beautiful Day Realty |
| `/buy` | Buying a Home in Houma |
| `/sell` | Sell Your Home in Houma |
| `/relocate` | Relocating to South Louisiana |
| `/rentals` | Vacation & Short-Term Rentals |
| `/our-team` | Meet Our Team |
| `/our-team/karly-rodrigue` | Karly Rodrigue |
| `/our-team/angela-fanguy` | Angela Fanguy |
| `/our-team/sarah-smith` | Sarah Smith |
| `/communities` | Explore South Louisiana Communities |
| `/communities/houma` | Houma Real Estate & Community Guide |
| `/communities/bayou-cane` | Bayou Cane Real Estate & Community Guide |
| `/communities/thibodaux` | Thibodaux Real Estate & Community Guide |
| `/communities/west-end` | West End Real Estate & Community Guide |
| `/guides` | South Louisiana Real Estate Guides |
| `/guides/flood-zones-insurance` | Flood zones and insurance in South Louisiana |
| `/guides/hurricane-preparedness` | Preparing your home for hurricane season |
| `/guides/schools` | Finding school information in Terrebonne and Lafourche |
| `/guides/jobs` | Working in South Louisiana |
| `/guides/waterfront-living` | What to know about bayou and waterfront living |
| `/guides/culture-food` | Discover South Louisiana food, culture and festivals |
| `/home-valuation` | Request a Home Valuation |
| `/showing` | Request a Showing |
| `/relocation-guide` | Request a Relocation Guide |
| `/contact` | Contact Beautiful Day Realty |
| `/privacy` | Privacy Policy |
| `/accessibility` | Accessibility |

External property search is a configured URL, not a local search page. No invented filtered URLs. Draft guides and unapproved profiles stay unpublished until reviewed.

## 6. Page specs

### `/`

**1. Hero; split text and local home photo** — Purpose: Every beautiful day begins with home.

Headline: Every beautiful day begins with home.

Copy: Buying, selling or starting a new chapter in South Louisiana? Beautiful Day Realty brings local knowledge and personal guidance to every step of your move.

CTA: Search Homes → external search; Let’s Talk → /contact

**2. Slim trust strip** — Purpose: Locally owned. Personally invested.

Headline: Locally owned. Personally invested.

Copy: Serving Houma and communities across Terrebonne and Lafourche parishes.

CTA: None

**3. Four editorial service cards** — Purpose: Your next chapter starts here.

Headline: Your next chapter starts here.

Copy: Find a home that feels right, prepare to sell, explore a new community or plan a short-term stay.

CTA: Buy /buy; Sell /sell; Relocate /relocate; Rentals /rentals

**4. Broker portrait and text** — Purpose: Meet Karly Rodrigue

Headline: Meet Karly Rodrigue

Copy: Beautiful Day Realty is led by Karly Rodrigue, broker and owner. Our approach begins with listening to what matters to you.

CTA: Meet Our Team /our-team

**5. Three agent cards** — Purpose: Real people. Real connections.

Headline: Real people. Real connections.

Copy: Meet the local professionals behind Beautiful Day Realty.

CTA: Individual agent profiles

**6. Community photo grid** — Purpose: Life in South Louisiana

Headline: Life in South Louisiana

Copy: From familiar streets to peaceful bayous, discover the places that make this region home.

CTA: Explore Communities /communities

**7. Three article cards** — Purpose: Good to know before you move

Headline: Good to know before you move

Copy: Explore practical guidance on flood insurance, preparing to sell and relocating to the area.

CTA: Read Our Guides /guides

**8. Conditional approved reviews** — Purpose: In our clients’ words

Headline: In our clients’ words

Copy: Render only approved verbatim reviews; hide entire section if none.

CTA: None

**9. Dark closing band** — Purpose: Let’s talk about what comes next.

Headline: Let’s talk about what comes next.

Copy: You don’t have to have everything figured out. Start with a conversation.

CTA: Contact Us /contact

### `/buy`

**1. Split hero** — Purpose: Find a place that feels like home.

Headline: Find a place that feels like home.

Copy: Whether this is your first purchase or your next move, we can help you understand your options.

CTA: Search Homes → external

**2. Numbered steps** — Purpose: A clearer path to homeownership

Headline: A clearer path to homeownership

Copy: Discuss your goals and financing, explore properties, review offers and inspections, and prepare for closing. Ask about representation and compensation before touring.

CTA: Request a Showing /showing

**3. Resource links** — Purpose: Know before you buy

Headline: Know before you buy

Copy: Consider flood exposure, insurance quotes, roof condition and ongoing ownership costs before committing.

CTA: Read Our Guides /guides

**4. Closing CTA** — Purpose: Ready when you are.

Headline: Ready when you are.

Copy: Tell us what you are looking for.

CTA: Contact an Agent /contact

### `/sell`

**1. Split hero** — Purpose: Make your next move with confidence.

Headline: Make your next move with confidence.

Copy: Selling a home is more than putting a sign in the yard. Start with a conversation about your goals, timing and property.

CTA: Request a Home Valuation /home-valuation

**2. Steps** — Purpose: A thoughtful approach to selling

Headline: A thoughtful approach to selling

Copy: We discuss your property, review comparable sales, plan presentation and marketing, and help you navigate offers through closing.

CTA: Request a Valuation /home-valuation

**3. FAQ** — Purpose: What should I do before listing?

Headline: What should I do before listing?

Copy: Gather property records, discuss repairs and disclosures, and review insurance and flood information. We can help you decide which preparations make sense.

CTA: Talk With Us /contact

### `/relocate`

**1. Photo hero** — Purpose: A new place to call home.

Headline: A new place to call home.

Copy: Moving to South Louisiana? Get familiar with communities, everyday travel, local services and the questions worth asking before you buy.

CTA: Request the Relocation Guide /relocation-guide

**2. Resource grid** — Purpose: Get to know the area

Headline: Get to know the area

Copy: Explore schools through official district resources, local employment, healthcare, insurance and hurricane preparedness.

CTA: Explore Communities /communities

**3. CTA** — Purpose: Let’s make your move a little easier.

Headline: Let’s make your move a little easier.

Copy: Tell us where you are moving from and what you need.

CTA: Contact Us /contact

### `/rentals`

**1. Photo hero** — Purpose: Find a place for your stay.

Headline: Find a place for your stay.

Copy: Visiting South Louisiana or looking for temporary accommodation? Tell us about your dates and needs so we can discuss available options.

CTA: Ask About Rentals /contact?interest=rentals

**2. Information** — Purpose: Plan your stay

Headline: Plan your stay

Copy: Availability, rates, minimum stays and local rental rules vary by property. Confirm details before making arrangements.

CTA: Send an Inquiry /contact?interest=rentals

### `/our-team`

**1. Centered introduction** — Purpose: Real people. Real connections.

Headline: Real people. Real connections.

Copy: Meet the local professionals behind Beautiful Day Realty.

CTA: None

**2. Three equal portrait cards** — Purpose: Our team

Headline: Our team

Copy: Karly Rodrigue — Broker & Owner. Angela Fanguy — Real Estate Agent. Sarah Smith — Real Estate Agent.

CTA: Meet Karly; Meet Angela; Meet Sarah → individual profiles

**3. Closing CTA** — Purpose: Find the right person to guide you.

Headline: Find the right person to guide you.

Copy: Tell us what you need and we can help you get started.

CTA: Contact Us /contact

### `/our-team/karly-rodrigue`

**1. Portrait and introduction** — Purpose: Karly Rodrigue

Headline: Karly Rodrigue

Copy: Broker & Owner. Karly Rodrigue is the broker and owner of Beautiful Day Realty. With experience in Houma and surrounding communities, she helps buyers and sellers navigate their next move with local knowledge and personal guidance.

CTA: Connect With Karly → /contact?agent=karly-rodrigue

**2. Service areas; omit if unconfirmed** — Purpose: Local perspective

Headline: Local perspective

Copy: Houma, Bayou Cane, Thibodaux, West End.

CTA: Explore Communities /communities

**3. Agent-specific inquiry** — Purpose: Let’s talk about your next move.

Headline: Let’s talk about your next move.

Copy: Share a little about your goals and how we can reach you.

CTA: Submit inquiry; preselect agent

### `/our-team/angela-fanguy`

**1. Portrait and introduction** — Purpose: Angela Fanguy

Headline: Angela Fanguy

Copy: Real Estate Agent. Angela Fanguy is a real estate agent with Beautiful Day Realty. Connect with Angela to discuss your real estate goals and the next steps in your move.

CTA: Connect With Angela → /contact?agent=angela-fanguy

**2. Service areas; omit if unconfirmed** — Purpose: Local perspective

Headline: Local perspective

Copy: Ask Angela about the communities she serves.

CTA: Explore Communities /communities

**3. Agent-specific inquiry** — Purpose: Let’s talk about your next move.

Headline: Let’s talk about your next move.

Copy: Share a little about your goals and how we can reach you.

CTA: Submit inquiry; preselect agent

### `/our-team/sarah-smith`

**1. Portrait and introduction** — Purpose: Sarah Smith

Headline: Sarah Smith

Copy: Real Estate Agent. Sarah Smith is a real estate agent with Beautiful Day Realty, serving Houma and surrounding South Louisiana communities. With experience representing buyers and sellers, Sarah brings a local perspective to your next move.

CTA: Connect With Sarah → /contact?agent=sarah-smith

**2. Service areas; omit if unconfirmed** — Purpose: Local perspective

Headline: Local perspective

Copy: Houma, Thibodaux, Bayou Blue, Gray, Larose, Cocodrie, Summerfield Place.

CTA: Explore Communities /communities

**3. Agent-specific inquiry** — Purpose: Let’s talk about your next move.

Headline: Let’s talk about your next move.

Copy: Share a little about your goals and how we can reach you.

CTA: Submit inquiry; preselect agent

### `/communities`

**1. Editorial hero** — Purpose: Find your place in South Louisiana.

Headline: Find your place in South Louisiana.

Copy: Explore local communities and practical considerations for your next move.

CTA: None

**2. Community cards** — Purpose: Get to know the area

Headline: Get to know the area

Copy: Explore Houma, Bayou Cane, Thibodaux and West End.

CTA: Individual community guides

**3. CTA** — Purpose: Not sure where to start?

Headline: Not sure where to start?

Copy: Tell us what matters to you, from commute to property features.

CTA: Contact Us /contact

### `/communities/houma`

**1. Local photo hero** — Purpose: Life in Houma

Headline: Life in Houma

Copy: Explore the parish seat of Terrebonne Parish, its downtown, waterways and residential areas.

CTA: Search Houma Homes → external verified deep link or search homepage

**2. Practical guide** — Purpose: What to consider before moving

Headline: What to consider before moving

Copy: Check travel routes, school attendance boundaries, flood maps, insurance quotes and property-specific utilities. Conditions vary by address.

CTA: Read Our Guides /guides

**3. CTA** — Purpose: Explore with local guidance.

Headline: Explore with local guidance.

Copy: Tell us about the property and location you have in mind.

CTA: Contact Us /contact

### `/communities/bayou-cane`

**1. Local photo hero** — Purpose: Life in Bayou Cane

Headline: Life in Bayou Cane

Copy: Explore this community near Houma and consider access to daily services and travel routes.

CTA: Search Bayou Cane Homes → external verified deep link or search homepage

**2. Practical guide** — Purpose: What to consider before moving

Headline: What to consider before moving

Copy: Check travel routes, school attendance boundaries, flood maps, insurance quotes and property-specific utilities. Conditions vary by address.

CTA: Read Our Guides /guides

**3. CTA** — Purpose: Explore with local guidance.

Headline: Explore with local guidance.

Copy: Tell us about the property and location you have in mind.

CTA: Contact Us /contact

### `/communities/thibodaux`

**1. Local photo hero** — Purpose: Life in Thibodaux

Headline: Life in Thibodaux

Copy: Discover the Lafourche Parish community known for its historic downtown and Nicholls State University.

CTA: Search Thibodaux Homes → external verified deep link or search homepage

**2. Practical guide** — Purpose: What to consider before moving

Headline: What to consider before moving

Copy: Check travel routes, school attendance boundaries, flood maps, insurance quotes and property-specific utilities. Conditions vary by address.

CTA: Read Our Guides /guides

**3. CTA** — Purpose: Explore with local guidance.

Headline: Explore with local guidance.

Copy: Tell us about the property and location you have in mind.

CTA: Contact Us /contact

### `/communities/west-end`

**1. Local photo hero** — Purpose: Life in West End

Headline: Life in West End

Copy: Explore the West End area with local guidance; confirm its boundaries and neighborhood terminology with the brokerage.

CTA: Search West End Homes → external verified deep link or search homepage

**2. Practical guide** — Purpose: What to consider before moving

Headline: What to consider before moving

Copy: Check travel routes, school attendance boundaries, flood maps, insurance quotes and property-specific utilities. Conditions vary by address.

CTA: Read Our Guides /guides

**3. CTA** — Purpose: Explore with local guidance.

Headline: Explore with local guidance.

Copy: Tell us about the property and location you have in mind.

CTA: Contact Us /contact

### `/guides`

**1. Intro** — Purpose: Local knowledge worth sharing.

Headline: Local knowledge worth sharing.

Copy: Useful information for making informed decisions about your next move.

CTA: None

**2. Article grid** — Purpose: Explore our guides

Headline: Explore our guides

Copy: Browse practical resources on homeownership, local life and relocation.

CTA: Published article links only

**3. Newsletter** — Purpose: A little local insight in your inbox.

Headline: A little local insight in your inbox.

Copy: Sign up for occasional real estate and community updates.

CTA: Subscribe

### `/guides/flood-zones-insurance`

**1. Article header** — Purpose: Flood zones and insurance in South Louisiana

Headline: Flood zones and insurance in South Louisiana

Copy: Understand flood maps and insurance questions before buying.

CTA: None

**2. Readable article body** — Purpose: What to know

Headline: What to know

Copy: Look up the address using FEMA’s Map Service Center; ask about elevation certificates and flood history; obtain property-specific flood and homeowners quotes; discuss lender requirements. A low-risk designation does not mean no risk.

CTA: None

**3. Source panel** — Purpose: Where to learn more

Headline: Where to learn more

Copy: FEMA Map Service Center; Louisiana Department of Insurance — add verified official links and review date before publication.

CTA: None

**4. CTA** — Purpose: Have questions about a particular property?

Headline: Have questions about a particular property?

Copy: We can help you identify questions to discuss with the appropriate professionals.

CTA: Contact Us /contact

### `/guides/hurricane-preparedness`

**1. Article header** — Purpose: Preparing your home for hurricane season

Headline: Preparing your home for hurricane season

Copy: Plan ahead for storm season and protect important records.

CTA: None

**2. Readable article body** — Purpose: What to know

Headline: What to know

Copy: Review evacuation routes and official alerts; prepare supplies and documents; discuss roof, shutters and insurance deductibles; follow official instructions during emergencies.

CTA: None

**3. Source panel** — Purpose: Where to learn more

Headline: Where to learn more

Copy: Get a Game Plan Louisiana; parish emergency management — add verified official links and review date before publication.

CTA: None

**4. CTA** — Purpose: Have questions about a particular property?

Headline: Have questions about a particular property?

Copy: We can help you identify questions to discuss with the appropriate professionals.

CTA: Contact Us /contact

### `/guides/schools`

**1. Article header** — Purpose: Finding school information in Terrebonne and Lafourche

Headline: Finding school information in Terrebonne and Lafourche

Copy: Find official school information and verify attendance boundaries.

CTA: None

**2. Readable article body** — Purpose: What to know

Headline: What to know

Copy: Use parish district directories; verify address-specific assignments directly; review Louisiana Department of Education resources; ask about enrollment and transportation. Avoid subjective school rankings or steering.

CTA: None

**3. Source panel** — Purpose: Where to learn more

Headline: Where to learn more

Copy: Terrebonne and Lafourche school districts; Louisiana Department of Education — add verified official links and review date before publication.

CTA: None

**4. CTA** — Purpose: Have questions about a particular property?

Headline: Have questions about a particular property?

Copy: We can help you identify questions to discuss with the appropriate professionals.

CTA: Contact Us /contact

### `/guides/jobs`

**1. Article header** — Purpose: Working in South Louisiana

Headline: Working in South Louisiana

Copy: Explore local employment resources and commute considerations.

CTA: None

**2. Readable article body** — Purpose: What to know

Headline: What to know

Copy: Research marine, energy, healthcare, education and other employers; use official job boards; test commute routes; verify openings and schedules directly.

CTA: None

**3. Source panel** — Purpose: Where to learn more

Headline: Where to learn more

Copy: Louisiana Workforce Commission; employer career pages — add verified official links and review date before publication.

CTA: None

**4. CTA** — Purpose: Have questions about a particular property?

Headline: Have questions about a particular property?

Copy: We can help you identify questions to discuss with the appropriate professionals.

CTA: Contact Us /contact

### `/guides/waterfront-living`

**1. Article header** — Purpose: What to know about bayou and waterfront living

Headline: What to know about bayou and waterfront living

Copy: Explore the practical considerations of owning waterfront property.

CTA: None

**2. Readable article body** — Purpose: What to know

Headline: What to know

Copy: Ask about bulkheads, drainage, access, elevation, insurance, permits and maintenance; obtain professional inspections; verify water access and restrictions.

CTA: None

**3. Source panel** — Purpose: Where to learn more

Headline: Where to learn more

Copy: Parish permitting offices; FEMA; US Army Corps of Engineers — add verified official links and review date before publication.

CTA: None

**4. CTA** — Purpose: Have questions about a particular property?

Headline: Have questions about a particular property?

Copy: We can help you identify questions to discuss with the appropriate professionals.

CTA: Contact Us /contact

### `/guides/culture-food`

**1. Article header** — Purpose: Discover South Louisiana food, culture and festivals

Headline: Discover South Louisiana food, culture and festivals

Copy: Explore the traditions and local experiences that make South Louisiana distinctive.

CTA: None

**2. Readable article body** — Purpose: What to know

Headline: What to know

Copy: Introduce Cajun and regional food traditions, local museums, waterways and festivals; link to official event calendars and verify dates before visiting.

CTA: None

**3. Source panel** — Purpose: Where to learn more

Headline: Where to learn more

Copy: Houma and Lafourche tourism organizations; event organizers — add verified official links and review date before publication.

CTA: None

**4. CTA** — Purpose: Have questions about a particular property?

Headline: Have questions about a particular property?

Copy: We can help you identify questions to discuss with the appropriate professionals.

CTA: Contact Us /contact

### `/home-valuation`

**1. Intro and form split** — Purpose: What could your home be worth?

Headline: What could your home be worth?

Copy: Tell us about your property. We can discuss comparable sales and the factors that influence its potential market value. This is not an appraisal.

CTA: Submit request

**2. Contact panel** — Purpose: Prefer a conversation?

Headline: Prefer a conversation?

Copy: Beautiful Day Realty, LLC · 210 Edith St, Houma, LA 70360. Display verified phone and hours only.

CTA: Call brokerage when verified

### `/showing`

**1. Intro and form split** — Purpose: Let’s take a closer look.

Headline: Let’s take a closer look.

Copy: Share the property you are interested in and your preferred times. A request is not a confirmed appointment.

CTA: Submit request

**2. Contact panel** — Purpose: Prefer a conversation?

Headline: Prefer a conversation?

Copy: Beautiful Day Realty, LLC · 210 Edith St, Houma, LA 70360. Display verified phone and hours only.

CTA: Call brokerage when verified

### `/relocation-guide`

**1. Intro and form split** — Purpose: Start planning your South Louisiana move.

Headline: Start planning your South Louisiana move.

Copy: Tell us a little about your plans and request our relocation resources.

CTA: Submit request

**2. Contact panel** — Purpose: Prefer a conversation?

Headline: Prefer a conversation?

Copy: Beautiful Day Realty, LLC · 210 Edith St, Houma, LA 70360. Display verified phone and hours only.

CTA: Call brokerage when verified

### `/contact`

**1. Intro and form split** — Purpose: Let’s talk about what comes next.

Headline: Let’s talk about what comes next.

Copy: Whether you are ready to move or just exploring your options, we would love to hear from you.

CTA: Submit request

**2. Contact panel** — Purpose: Prefer a conversation?

Headline: Prefer a conversation?

Copy: Beautiful Day Realty, LLC · 210 Edith St, Houma, LA 70360. Display verified phone and hours only.

CTA: Call brokerage when verified

### `/privacy`

**1. Legal text; draft pending approval** — Purpose: Privacy policy

Headline: Privacy policy

Copy: We use information you submit to respond to your inquiry. Before launch, confirm actual processors, retention, disclosures, cookies, analytics, rights and contact procedures; replace this draft with an accurate approved policy.

CTA: None

### `/accessibility`

**1. Legal text** — Purpose: Accessibility

Headline: Accessibility

Copy: We aim to make our website usable by everyone. If you encounter a barrier or need information in another format, please contact us and describe the issue.

CTA: Contact Us /contact

## 7. Components
- Header: black, original logo, links Buy, Sell, Relocate, Communities, Our Team, Guides; prominent Search Homes and Contact. Rentals in navigation or services menu. Mobile native details/summary navigation with visible focus; no hover-only menu. Current page aria-current. Skip link.
- Footer: logo, brokerage address, verified contact details, service links, privacy/accessibility, Equal Housing statement and required brokerage disclosures. No invented social links.
- Hero: editorial split on desktop, stacked mobile, one H1, real photography, no autoplay or slider.
- Service/community/article card: image, heading, description, one clear link; no nested interactive elements. Omit missing image rather than fabricate.
- Agent card/profile: data-driven; Karly first, Angela and Sarah next; approved portrait, bio, role, verified contact, service areas. No statistics fields or sections. Hide unapproved reviews. Never use stock portraits as agents.
- Testimonial: only Karly-provided approved exact quotes and attribution; hide if empty; no carousel required.
- Lead form: native SSR POST, unique FormName, antiforgery, server validation, field errors and summary, success and recoverable failure. Preserve values on validation errors; avoid duplicate submissions; do not claim success until persistence succeeds.
- External search link: normal anchor, configured allowlisted HTTPS origin, same tab by default; label destination clearly. Deep links only after verification.
- Breadcrumbs: visible on interior pages, semantic nav and ordered list.
- Article: readable 70ch column, author and actual reviewed date, sources, related guides.
- Error pages: friendly 404 with home/contact/search links; generic 500 without technical details.

Implementation: inspect existing repo first; adapt namespaces, routes and services rather than creating a second app. Public pages static SSR, no interactive render modes, no CSS framework. Use semantic HTML, plain CSS and minimal vanilla JS only if essential. Use standard Blazor static SSR EditForm with unique FormName and SupplyParameterFromForm or existing equivalent; validate server-side. Keep secrets server-side. Do not enable deployment or production email until configured.

## 8. Lead forms
All forms: visible labels, required markers explained, appropriate autocomplete/input types, optional phone except when callback selected; require at least one usable contact channel (email required for guide/newsletter). No mandatory marketing consent for inquiries. Link privacy policy. Server-side rate limits, honeypot, antiforgery, length limits, HTML encoding, allowlisted agent IDs, no sensitive financial data. Persist securely before notification; retry failed notification without duplicating lead. No PII in analytics or query strings. POST-redirect-GET where supported; accessible confirmation with next steps.

| Form | Required | Optional | Success copy |
|---|---|---|---|
| General inquiry | Name, email or phone, interest, message | Agent, preferred contact method | Thank you. Your inquiry has been received. |
| Valuation | Name, email or phone, property address | Beds, baths, condition, timeline, notes | Thank you. We have received your valuation request. |
| Showing | Name, email or phone, property address or listing ID, preferred date/time | Alternate time, agent, notes | Your showing request has been received. An agent will contact you to confirm availability. |
| Relocation | Name, email | Current city, move timeframe, target area, phone, questions | Thank you. Your relocation guide request has been received. |
| Agent inquiry | Name, email or phone, message, validated agent ID | Interest, contact preference | Your inquiry has been received for [agent name]. |
| Newsletter | Email, explicit subscription consent | First name | Check your email to confirm your subscription. |

Newsletter requires a configured double opt-in workflow and unsubscribe mechanism; hide until operational. Relocation guide must exist and delivery must be configured before promising a download; otherwise use the request copy above. Store consent timestamp and policy version. Route agent inquiries to verified agent destination or approved brokerage fallback. Do not publish Sarah’s shared candidate phone as direct contact. No fake response-time promise. Track successful submissions only, not form contents.

## 9. Local content plan

### Flood zones and insurance in South Louisiana
Outline: Look up the address using FEMA’s Map Service Center; ask about elevation certificates and flood history; obtain property-specific flood and homeowners quotes; discuss lender requirements. A low-risk designation does not mean no risk.
Sources to verify: FEMA Map Service Center; Louisiana Department of Insurance.

### Preparing your home for hurricane season
Outline: Review evacuation routes and official alerts; prepare supplies and documents; discuss roof, shutters and insurance deductibles; follow official instructions during emergencies.
Sources to verify: Get a Game Plan Louisiana; parish emergency management.

### Finding school information in Terrebonne and Lafourche
Outline: Use parish district directories; verify address-specific assignments directly; review Louisiana Department of Education resources; ask about enrollment and transportation. Avoid subjective school rankings or steering.
Sources to verify: Terrebonne and Lafourche school districts; Louisiana Department of Education.

### Working in South Louisiana
Outline: Research marine, energy, healthcare, education and other employers; use official job boards; test commute routes; verify openings and schedules directly.
Sources to verify: Louisiana Workforce Commission; employer career pages.

### What to know about bayou and waterfront living
Outline: Ask about bulkheads, drainage, access, elevation, insurance, permits and maintenance; obtain professional inspections; verify water access and restrictions.
Sources to verify: Parish permitting offices; FEMA; US Army Corps of Engineers.

### Discover South Louisiana food, culture and festivals
Outline: Introduce Cajun and regional food traditions, local museums, waterways and festivals; link to official event calendars and verify dates before visiting.
Sources to verify: Houma and Lafourche tourism organizations; event organizers.


Launch with flood/insurance, relocation, and waterfront guides first; add remaining guides after local review. Expand the article briefs into substantive reviewed articles before indexing; no thin location doorway pages. Use objective school information and avoid demographic targeting, neighborhood steering, or unsupported safety claims. Review flood and insurance content at least annually and when rules change; verify event dates each season. Confirm whether a third parish is actually served; use only Terrebonne and Lafourche until confirmed.

## 10. SEO

- `/` — Title: Beautiful Day Realty | Houma & South Louisiana Real Estate
  - Description: Buy, sell or relocate with personal guidance from Beautiful Day Realty in Houma, Louisiana.

- `/buy` — Title: Buying a Home in Houma | Beautiful Day Realty
  - Description: Explore the homebuying process in South Louisiana with local guidance and access to property search.

- `/sell` — Title: Sell Your Home in Houma | Beautiful Day Realty
  - Description: Get thoughtful guidance on preparing, pricing and selling your South Louisiana home.

- `/relocate` — Title: Relocating to South Louisiana | Beautiful Day Realty
  - Description: Plan your move to Houma, Thibodaux and nearby communities with practical local resources.

- `/rentals` — Title: Vacation & Short-Term Rentals | Beautiful Day Realty
  - Description: Ask Beautiful Day Realty about vacation and short-term rental options in South Louisiana.

- `/our-team` — Title: Meet Our Team | Beautiful Day Realty
  - Description: Meet Karly Rodrigue, Angela Fanguy and Sarah Smith at Beautiful Day Realty in Houma.

- `/our-team/karly-rodrigue` — Title: Karly Rodrigue | Beautiful Day Realty
  - Description: Meet Karly Rodrigue at Beautiful Day Realty in Houma, Louisiana, and discuss your next real estate move.

- `/our-team/angela-fanguy` — Title: Angela Fanguy | Beautiful Day Realty
  - Description: Meet Angela Fanguy at Beautiful Day Realty in Houma, Louisiana, and discuss your next real estate move.

- `/our-team/sarah-smith` — Title: Sarah Smith | Beautiful Day Realty
  - Description: Meet Sarah Smith at Beautiful Day Realty in Houma, Louisiana, and discuss your next real estate move.

- `/communities` — Title: Explore South Louisiana Communities | Beautiful Day Realty
  - Description: Discover Houma, Bayou Cane, Thibodaux, West End and nearby South Louisiana communities.

- `/communities/houma` — Title: Houma Real Estate & Community Guide | Beautiful Day Realty
  - Description: Explore Houma, Louisiana, with practical homebuying and relocation guidance from Beautiful Day Realty.

- `/communities/bayou-cane` — Title: Bayou Cane Real Estate & Community Guide | Beautiful Day Realty
  - Description: Explore Bayou Cane, Louisiana, with practical homebuying and relocation guidance from Beautiful Day Realty.

- `/communities/thibodaux` — Title: Thibodaux Real Estate & Community Guide | Beautiful Day Realty
  - Description: Explore Thibodaux, Louisiana, with practical homebuying and relocation guidance from Beautiful Day Realty.

- `/communities/west-end` — Title: West End Real Estate & Community Guide | Beautiful Day Realty
  - Description: Explore West End, Louisiana, with practical homebuying and relocation guidance from Beautiful Day Realty.

- `/guides` — Title: South Louisiana Real Estate Guides | Beautiful Day Realty
  - Description: Practical guides to flood insurance, hurricane preparation, relocation and living in South Louisiana.

- `/guides/flood-zones-insurance` — Title: Flood zones and insurance in South Louisiana | Beautiful Day Realty
  - Description: Understand flood maps and insurance questions before buying.

- `/guides/hurricane-preparedness` — Title: Preparing your home for hurricane season | Beautiful Day Realty
  - Description: Plan ahead for storm season and protect important records.

- `/guides/schools` — Title: Finding school information in Terrebonne and Lafourche | Beautiful Day Realty
  - Description: Find official school information and verify attendance boundaries.

- `/guides/jobs` — Title: Working in South Louisiana | Beautiful Day Realty
  - Description: Explore local employment resources and commute considerations.

- `/guides/waterfront-living` — Title: What to know about bayou and waterfront living | Beautiful Day Realty
  - Description: Explore the practical considerations of owning waterfront property.

- `/guides/culture-food` — Title: Discover South Louisiana food, culture and festivals | Beautiful Day Realty
  - Description: Explore the traditions and local experiences that make South Louisiana distinctive.

- `/home-valuation` — Title: Request a Home Valuation | Beautiful Day Realty
  - Description: Tell us about your property. We can discuss comparable sales and the factors that influence its potential market value. This is not an appraisal.

- `/showing` — Title: Request a Showing | Beautiful Day Realty
  - Description: Share the property you are interested in and your preferred times. A request is not a confirmed appointment.

- `/relocation-guide` — Title: Request a Relocation Guide | Beautiful Day Realty
  - Description: Tell us a little about your plans and request our relocation resources.

- `/contact` — Title: Contact Beautiful Day Realty | Beautiful Day Realty
  - Description: Whether you are ready to move or just exploring your options, we would love to hear from you.

- `/privacy` — Title: Privacy Policy | Beautiful Day Realty
  - Description: Learn how Beautiful Day Realty handles website inquiries and personal information.

- `/accessibility` — Title: Accessibility | Beautiful Day Realty
  - Description: Learn about our accessibility commitment and how to report a website barrier.


Use unique canonical HTTPS URLs, server-rendered title and description, Open Graph image and metadata, XML sitemap of approved indexable pages, robots.txt and appropriate noindex for drafts/confirmation pages. Avoid duplicate filtered pages. Add BreadcrumbList for actual breadcrumb paths and Person schema on approved agent profiles linked to brokerage. No aggregate ratings or sales statistics. JSON-LD brokerage template below; substitute actual canonical origin at runtime, serialize safely, omit unknown fields rather than publishing placeholders. RealEstateAgent is a subtype of LocalBusiness.

```json
{
  "@context": "https://schema.org",
  "@type": "RealEstateAgent",
  "@id": "{{canonicalOrigin}}/#brokerage",
  "name": "Beautiful Day Realty, LLC",
  "url": "{{canonicalOrigin}}/",
  "logo": "{{canonicalOrigin}}/images/BeautifulDayRealty_logo.webp",
  "address": {
    "@type": "PostalAddress",
    "streetAddress": "210 Edith St",
    "addressLocality": "Houma",
    "addressRegion": "LA",
    "postalCode": "70360",
    "addressCountry": "US"
  },
  "areaServed": [
    {
      "@type": "AdministrativeArea",
      "name": "Terrebonne Parish"
    },
    {
      "@type": "AdministrativeArea",
      "name": "Lafourche Parish"
    }
  ]
}
```

Google Business Profile: verify ownership, official business name, eligible office address, category, service areas, phone, hours and website URL. Keep consistent across site and directories. Use genuine office/team photos and request honest reviews without incentives or gating. Do not import reviews without Karly’s permission. Set up Search Console and privacy-conscious conversion tracking for external search, call clicks and successful forms. No fabricated location or hours.

Accessibility acceptance: WCAG 2.2 AA; keyboard-only navigation, skip link, logical headings, visible focus not obscured by sticky UI, accessible names, form error association, status announcements, 320 CSS px reflow, 200% text zoom, 400% browser zoom, reduced motion, minimum 24 CSS px targets (prefer 44–48), meaningful alt text and empty alt for decorative images. Test with axe plus manual keyboard and screen-reader checks. No accessibility overlay. Test external search accessibility separately; identify external destination.

## 11. Imagery
Shoot Karly, Angela and Sarah individually in consistent natural light, waist-up and full portrait; team photo; Karly at office desk; candid conversation with consent; exterior and interior office; authentic Houma streets, Thibodaux downtown, bayou scenes, modest and upscale homes, porches and interiors with permission. Capture horizontal hero and vertical card crops with negative space. Use original logo asset unchanged on black. Stock may fill lifestyle gaps only; license and record provenance, never imply stock home is listed or stock person is an agent. Avoid exaggerated luxury imagery. Use responsive AVIF/WebP, explicit dimensions, eager hero only and lazy below fold; meaningful alt text. No AI portraits of agents.

## 12. Open questions
Confirm agent licenses, roles, biographies, portraits, direct phones and email routing; Karly’s experience duration; Angela’s service areas; Sarah’s phone (candidate matches Karly); office address and public hours; exact service territory and third parish if any; external search URL and supported filters; rental service scope; approved reviews and permissions; logo source and image rights; required Louisiana brokerage advertising disclosures and license identifiers; Equal Housing language; privacy practices, email provider, retention, newsletter cadence and relocation guide availability; canonical domain and analytics consent requirements. Do not publish unconfirmed details. No sales statistics even if supplied later unless user changes scope.
