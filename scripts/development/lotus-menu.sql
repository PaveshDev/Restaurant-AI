-- Local Lotus rehearsal only. Preserve edits when run again.
BEGIN;
DO $$ BEGIN
 IF current_database() <> 'restaurantai_sandbox' THEN RAISE EXCEPTION 'Expected sandbox'; END IF;
END $$;
CREATE TEMP TABLE additions(category, position, dish, description, price, photo) ON COMMIT DROP AS VALUES
('Burgers & bites', 0, 'Double Burger', 'Two beef patties with cheese, lettuce and pickles on a sesame bun.', 1250, 'https://res.cloudinary.com/sywxhgqj/image/upload/v1798213173/restaurantai/lotus/burger-fcd695e71037d0b0.png'),
('Burgers & bites', 1, 'Chicken Bites', 'Golden, crisp chicken bites with a tender centre.', 750, 'https://res.cloudinary.com/sywxhgqj/image/upload/v1798213176/restaurantai/lotus/chicken-8b42d79a84ce68b9.png'),
('Burgers & bites', 2, 'Golden Fries', 'Thin-cut potatoes, fried until golden and lightly salted.', 450, 'https://res.cloudinary.com/sywxhgqj/image/upload/v1798213284/restaurantai/lotus/fries-c42ede97051a7dba.png'),
('Sharing meals', 3, 'Burger Combo', 'A double burger with fries, chicken bites and a cold cola.', 1850, 'https://res.cloudinary.com/sywxhgqj/image/upload/v1798213227/restaurantai/lotus/combo-538455fc0d3a1a68.png'),
('Sharing meals', 4, 'Bites Duo', 'Two buckets of crispy chicken bites to share.', 1350, 'https://res.cloudinary.com/sywxhgqj/image/upload/v1798213170/restaurantai/lotus/buckets-a09c0758b38bf398.png'),
('Sharing meals', 5, 'Feast Box', 'Burger, fries, chicken bites, cola and a soft serve to finish.', 2350, 'https://res.cloudinary.com/sywxhgqj/image/upload/v1798213348/restaurantai/lotus/mc-unlimited-0732723226d49225.png'),
('Drinks & desserts', 6, 'Iced Cola', 'Chilled sparkling cola poured over ice.', 350, 'https://res.cloudinary.com/sywxhgqj/image/upload/v1798213201/restaurantai/lotus/coco-cola-a80eaad80d918f66.png'),
('Drinks & desserts', 7, 'Soda Trio', 'Cola, orange and lemon-lime sodas served over ice.', 900, 'https://res.cloudinary.com/sywxhgqj/image/upload/v1798213222/restaurantai/lotus/drinks-combo-4e9d1d2de4e40844.png'),
('Drinks & desserts', 8, 'Cookie Swirl', 'Creamy soft serve folded with crunchy chocolate cookie pieces.', 600, 'https://res.cloudinary.com/sywxhgqj/image/upload/v1798213253/restaurantai/lotus/flurry-7d5e6e5579cff7a9.png');
INSERT INTO menu_categories ("Id","TenantId","RestaurantId","Name","SortOrder","IsActive","CreatedAtUtc")
SELECT gen_random_uuid(),r."TenantId",r."Id",a.category,a.position+1,true,now()
FROM restaurants r CROSS JOIN (SELECT category,min(position) position FROM additions GROUP BY category) a
WHERE r."Slug"='lotus-grove-colombo' AND NOT EXISTS
 (SELECT 1 FROM menu_categories c WHERE c."RestaurantId"=r."Id" AND c."Name"=a.category);
INSERT INTO menu_items ("Id","TenantId","RestaurantId","MenuCategoryId","Name","Description","Price","Currency","ImageUrl","IsAvailable","AllergenInfoVerified","SortOrder","CreatedAtUtc")
SELECT gen_random_uuid(),r."TenantId",r."Id",c."Id",a.dish,a.description,a.price,'LKR',a.photo,true,false,a.position,now()
FROM restaurants r JOIN menu_categories c ON c."RestaurantId"=r."Id" JOIN additions a ON a.category=c."Name"
WHERE r."Slug"='lotus-grove-colombo' AND NOT EXISTS
 (SELECT 1 FROM menu_items m WHERE m."RestaurantId"=r."Id" AND m."Name"=a.dish);
COMMIT;
