# ChatGPT design handoff prompt

Paste everything below the line into ChatGPT. Then paste its full reply back to Claude.

---

I need your help designing a website for a very important client, and I want your best, most thoughtful work. Your output will be handed to another AI developer, Claude, who will build it. Please follow the output format at the end exactly.

**The client:** Karly Rodrigue is the broker and owner of **Beautiful Day Realty, LLC**, a small real estate firm at 210 Edith St, Houma, Louisiana 70360. She has about 9 years of experience in Houma, Bayou Cane, Thibodaux and West End. The firm helps people buy, sell, relocate, and find vacation or short-term rentals across the tri-parish area of South Louisiana: Terrebonne and Lafourche. Agents are Karly Rodrigue, (985) 870-0790, and Angela Fanguy, (985) 228-8471.

**Why this matters:** Karly is a special client. I don't want a generic realtor template. I want a site that feels premium, warm and personal, is clearly rooted in South Louisiana, and stands out from Zillow and the big franchises. It should earn trust and turn visitors into calls and inquiries.

**Her existing logo, which must be used as is:** an ornate silver skeleton key whose bit is shaped like a small house, above a flowing hand-script "Beautiful Day", with "REALTY, LLC" in wide-spaced bold sans-serif capitals. The logo is monochrome: black background, silver (about #C8C8C8) and gray (about #8A8A8A). Design around this logo. Don't add a second script font, and choose any accent color to work with black and silver.

**Technical constraints:**
- **Stack:** .NET 10 Blazor Web App. Public pages use static server-side rendering (SSR), with no client-side SPA framework.
- **Styling:** plain CSS with custom properties (design tokens). No Tailwind, Bootstrap or other CSS framework. Only minimal vanilla JavaScript, and only where it's essential.
- **Fonts:** free and self-hosted, such as Google Fonts files served locally.
- **Accessibility:** WCAG 2.2 AA, mobile-first, and respect for `prefers-reduced-motion`.
- **Listing search:** a separate site handles it, and this site links to it. Don't design the search UI. Just include calls to action and links to it, such as "Search Houma homes" or "Homes in Thibodaux under $250k."
- **Unconfirmed content:** phone, hours, stats and reviews are editable placeholders. Use only reviews Karly provides.

**Please provide the following, in this order and with these headings:**

1. **Top 5 recommendations**, briefly.
2. **Brand:** positioning, voice and tone, and 3–5 tagline options with your pick.
3. **Design tokens:** one CSS `:root { ... }` code block with colors (hex), font families, a type scale, spacing, border radius, shadows and breakpoints. Include contrast ratios for the text and background pairs.
4. **Fonts:** names, weights to use, and why they pair with the script logo.
5. **Sitemap:** every page with its URL path.
6. **Page specs:** for each page, list the sections in order, and for each section give its purpose, layout description, headline, body copy and calls to action. Write real, final-quality copy, not lorem ipsum.
7. **Components:** a list of reusable UI components, such as the header, footer, hero, agent card, testimonial and lead form, with their states and behavior.
8. **Lead forms:** for each form, its fields, which are required, and what happens after submission.
9. **Local content plan:** articles and guides about flood zones and insurance, hurricane preparedness, schools, jobs, bayou living, and culture and food, with titles and outlines.
10. **SEO:** a title tag and meta description for each page, and the JSON-LD structured data (RealEstateAgent / LocalBusiness) as code.
11. **Imagery:** a photo shot list for Karly, plus stock photo direction.
12. **Open questions** for Karly.

Be specific and opinionated. Put code in code blocks, and use plain markdown everywhere else.
