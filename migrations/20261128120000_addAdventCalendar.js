// Christmas advent calendar: one reward per December day (1-25), one claim per player (and per Discord account) per day.
exports.up = async (knex) => {
    await knex.schema.createTable('advent_day', (t) => {
        t.integer('year').notNullable();
        t.smallint('day').notNullable();
        t.bigInteger('robux').notNullable().defaultTo(0);
        t.bigInteger('asset_id').nullable().references('id').inTable('asset');
        t.bigInteger('updated_by').notNullable().references('id').inTable('user');
        t.timestamp('updated_at', { useTz: true }).notNullable().defaultTo(knex.fn.now());
        t.primary(['year', 'day']);
    });
    await knex.raw(`ALTER TABLE advent_day
        ADD CHECK (day BETWEEN 1 AND 25),
        ADD CHECK (robux BETWEEN 0 AND 10000000),
        ADD CHECK ((robux > 0 AND asset_id IS NULL) OR (robux = 0 AND asset_id IS NOT NULL))`);
    await knex.schema.createTable('advent_claim', (t) => {
        t.integer('year').notNullable();
        t.smallint('day').notNullable();
        t.bigInteger('user_id').notNullable().references('id').inTable('user');
        // Discord id when the account has one (so a main and its alt share one claim), else "u<userId>"
        t.string('claim_key', 40).notNullable();
        t.bigInteger('robux').notNullable();
        t.bigInteger('asset_id').nullable().references('id').inTable('asset');
        t.bigInteger('user_asset_id').nullable().references('id').inTable('user_asset');
        t.timestamp('created_at', { useTz: true }).notNullable().defaultTo(knex.fn.now());
        t.primary(['year', 'day', 'user_id']);
        t.unique(['year', 'day', 'claim_key']);
        t.index(['user_id', 'year']);
    });
};

exports.down = async (knex) => {
    await knex.schema.dropTable('advent_claim');
    await knex.schema.dropTable('advent_day');
};
