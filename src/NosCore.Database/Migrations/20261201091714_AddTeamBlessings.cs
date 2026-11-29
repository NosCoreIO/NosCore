using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261201091714_AddTeamBlessings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:Enum:arena_type", "none,individual,family")
            .Annotation("Npgsql:Enum:audit_log_type", "account_creation,character_creation,email_update")
            .Annotation("Npgsql:Enum:authority_type", "user,moderator,game_master,administrator,root,closed,banned,unconfirmed")
            .Annotation("Npgsql:Enum:b_card_recipient", "none,enemy,caster")
            .Annotation("Npgsql:Enum:bazaar_operation_state", "pending,settled,compensated")
            .Annotation("Npgsql:Enum:bazaar_operation_type", "register,buy,modify,claim")
            .Annotation("Npgsql:Enum:buff_type", "good,neutral,bad")
            .Annotation("Npgsql:Enum:card_kind", "general,magic,toxic,disease")
            .Annotation("Npgsql:Enum:card_trigger", "none,spouse_in_group,arena_revival,low_level_character")
            .Annotation("Npgsql:Enum:character_class_type", "adventurer,swordsman,archer,mage,martial_artist")
            .Annotation("Npgsql:Enum:character_relation_type", "friend,hidden_spouse,spouse,blocked")
            .Annotation("Npgsql:Enum:character_state", "active,inactive")
            .Annotation("Npgsql:Enum:element_type", "neutral,fire,water,light,dark")
            .Annotation("Npgsql:Enum:equipment_type", "main_weapon,armor,hat,gloves,boots,secondary_weapon,necklace,ring,bracelet,mask,fairy,amulet,sp,costume_suit,costume_hat,weapon_skin,wing_skin,mini_pet")
            .Annotation("Npgsql:Enum:faction_type", "neutral,angel,demon")
            .Annotation("Npgsql:Enum:family_authority", "head,assistant,manager,member")
            .Annotation("Npgsql:Enum:family_authority_type", "none,put,all")
            .Annotation("Npgsql:Enum:family_log_type", "daily_message,raid_won,rainbow_battle,family_xp,family_level_up,level_up,item_upgraded,right_changed,authority_changed,family_managed,user_managed,ware_house_added,ware_house_removed")
            .Annotation("Npgsql:Enum:family_member_rank", "nothing,old_uncle,old_aunt,father,mother,uncle,aunt,brother,sister,spouse,brother2,sister2,old_son,old_daugter,middle_son,middle_daughter,young_son,young_daugter,old_little_son,old_little_daughter,little_son,little_daughter,middle_little_son,middle_little_daugter")
            .Annotation("Npgsql:Enum:family_quest_kind", "mission,achievement")
            .Annotation("Npgsql:Enum:family_upgrade_type", "warehouse,member_limit")
            .Annotation("Npgsql:Enum:gender_type", "male,female")
            .Annotation("Npgsql:Enum:hair_color_type", "dark_purple,yellow,blue,purple,orange,brown,green,dark_grey,light_blue,pink_red,light_yellow,light_pink,light_green,light_grey,sky_blue,black,dark_orange,dark_orange_variant2,dark_orange_variant3,dark_orange_variant4,dark_orange_variant5,dark_orange_variant6,light_orange,light_light_orange,light_light_light_orange,light_light_light_light_orange,super_light_orange,dark_yellow,light_light_yellow,kaki_yellow,super_light_yellow,super_light_yellow2,super_light_yellow3,little_dark_yellow,yellow_variant,yellow_variant1,yellow_variant2,yellow_variant3,yellow_variant4,yellow_variant5,yellow_variant6,yellow_variant7,yellow_variant8,yellow_variant9,green_variant,green_variant1,dark_green_variant,green_more_dark_variant,green_variant2,green_variant3,green_variant4,green_variant5,green_variant6,green_variant7,green_variant8,green_variant9,green_variant10,green_variant11,green_variant12,green_variant13,green_variant14,green_variant15,green_variant16,green_variant17,green_variant18,green_variant19,green_variant20,light_blue_variant1,light_blue_variant2,light_blue_variant3,light_blue_variant4,light_blue_variant5,light_blue_variant6,light_blue_variant7,light_blue_variant8,light_blue_variant9,light_blue_variant10,light_blue_variant11,light_blue_variant12,light_blue_variant13,dark_black,light_blue_variant14,light_blue_variant15,light_blue_variant16,light_blue_variant17,blue_variant,blue_variant_dark,blue_variant_dark_dark,blue_variant_dark_dark2,flash_blue,flash_blue_dark,flash_blue_dark2,flash_blue_dark3,flash_blue_dark4,flash_blue_dark5,flash_blue_dark6,flash_blue_dark7,flash_blue_dark8,flash_blue_dark9,white,flash_blue_dark10,flash_blue1,flash_blue2,flash_blue3,flash_blue4,flash_blue5,flash_purple,flash_light_purple,flash_light_purple2,flash_light_purple3,flash_light_purple4,flash_light_purple5,light_purple,purple_variant1,purple_variant2,purple_variant3,purple_variant4,purple_variant5,purple_variant6,purple_variant7,purple_variant8,purple_variant9,purple_variant10,purple_variant11,purple_variant12,purple_variant13,purple_variant14,purple_variant15")
            .Annotation("Npgsql:Enum:hair_style_type", "hair_style_a,hair_style_b,hair_style_c,hair_style_d,no_hair,french_braid,choppy_bangs,savage_choppy_bangs,faux_hawk_undercut,savage_faux_hawk_undercut,jelly_rolls")
            .Annotation("Npgsql:Enum:item_effect_type", "no_effect,teleport,apply_hair_die,refiner,apply_hair_style,restore_dignity,speaker,speech_bubble,apply_card,wig_dye,hair_style_dye,marriage_proposal,holder,medal_of_honour,undefined,gold,sp_charger,passive_skill_book,open_production,mate_capture,miniland_signpost,time_space_stone,dropped_sp_recharger,premium_sp_recharger,crafted_sp_recharger,friendship_wings,medal_of_erenia,adventurers_medal,self_introduction,specialist_medal,medal_of_friendship,mimis_medal,inventory_upgrade,ancelloans_blessing,guardian_angels_blessing,fairy_booster,pet_basket_upgrade,team_stone,raid_seal,simple_raid_box,apply_skin_partner,specialist_skin,suction_funnel,cooking_station,change_faction,permanent_inventory_upgrade,permanent_partner_backpack,permanent_pet_basket,permanent_inventory_ticket_upgrade,inventory_ticket_upgrade,tattoo_pattern,change_specialist_wings,change_gender,point_initialisation,renaming_card,sealed_tarot_card,tarot_card,red_amulet,blue_amulet,reinforcement_amulet,heroic,random_heroic,rarity_increase_amulet,heroic_rarity_increase_amulet,heroic_protection_amulet,family_experience_booster,class_box,attack_amulet,defense_amulet,item_pack,heat_resistance,play_effect,speed_booster,box_effect,vehicle,costume_scroll,sealed_vessel,gold_nos_merchant_upgrade,silver_nos_merchant_upgrade,pet_space_upgrade,pet_backpack_upgrade,cuarry_bank_vip_medal,cuarry_bank_savings_book,shell_identification,shell_option_removal,soul_revival,event_sp_upgrade_scroll,costume_fusion,event_specialist,minigame_durability_coupon,production_coupon,tarot_card_game,perfume,minigame_chest,release_scroll,arena_of_masters_ticket,sound_flower,relict,bandage,angel_base_flag,demon_base_flag,partner_skill_ticket,partner_skill_ticket_all,raid_collect_quest_item,buff_potions,marriage_separation")
            .Annotation("Npgsql:Enum:item_type", "weapon,armor,fashion,jewelery,specialist,box,shell,main,upgrade,production,map,special,potion,event,title,quest1,sell,food,snack,magical,part,teacher,ammo,quest2,house,garden,minigame,terrace,miniland_theme")
            .Annotation("Npgsql:Enum:map_type", "normal,time_space,miniland,raid,arena,land_of_death,act4,radikun_beach,act4raid,act4ship")
            .Annotation("Npgsql:Enum:map_type_type", "act1,act2,act3,act4,act42,act51,act52,act61,act62,act61a,act61d,comet_plain,mine1,mine2,meadow_of_mine,sunny_plain,fernon,fernon_f,cliff,land_of_the_dead,act32,cleft_of_darkness,citadel_angel,citadel_demon,oasis,celestial_spire")
            .Annotation("Npgsql:Enum:mate_type", "partner,pet")
            .Annotation("Npgsql:Enum:material_type", "none,cella_powder,soul_gem,complete_soul_gem,dimensional_force,dimensiolith_shard,equipment_protection_scroll,golden_equipment_protection_scroll,angels_feather,full_moon_crystal,green_soul,red_soul,blue_soul,dragon_skin,dragon_blood,dragon_heart,dragon_gem,lower_sp_protection_scroll,higher_sp_protection_scroll,river_sand,small_ruby_of_completion,small_sapphire_of_completion,small_obsidian_of_completion,small_topaz_of_completion,ruby_of_completion,sapphire_of_completion,obsidian_of_completion,topaz_of_completion,seed_of_power,saver,gillion_stone")
            .Annotation("Npgsql:Enum:minigame_type", "quarry,sawmill,firing_range,fishpond,typewriter,memory_table")
            .Annotation("Npgsql:Enum:miniland_state", "open,private,lock")
            .Annotation("Npgsql:Enum:monster_role", "none,onyx_dragon,faction_guardian")
            .Annotation("Npgsql:Enum:monster_type", "unknown,partner,npc,well,portal,boss,elite,peapod,special,gem_space_time")
            .Annotation("Npgsql:Enum:noscore_pocket_type", "equipment,main,etc,miniland,specialist,costume,wear,mount,raid,first_partner_inventory,second_partner_inventory,third_partner_inventory")
            .Annotation("Npgsql:Enum:npc_service", "equipment_upgrade,equipment_rarify,accessory_option,resistance_sum,specialist_card_upgrade,relict_examination,family_manager,specialist_card_perfection,tattoo_application")
            .Annotation("Npgsql:Enum:penalty_type", "muted,banned,block_exp,block_f_exp,block_rep,warning")
            .Annotation("Npgsql:Enum:portal_type", "ts_normal,closed,open,miniland,ts_end,ts_end_closed,exit,exit_closed,raid,effect,blue_raid,dark_raid,time_space,shop_teleport,map_portal")
            .Annotation("Npgsql:Enum:quest_reward_type", "none,gold,gold_per_monster,experience,experience_per_monster,job_experience,consecutive_item,etc_main_item,wear_item,reputation,gold_per_kill,experience_per_kill,job_experience_per_kill,not_repeatable,class_item,hero_experience,level,level_and_job_level")
            .Annotation("Npgsql:Enum:quest_type", "hunt,special_collect,collect_in_raid,brings,capture_without_getting_the_monster,capture,times_space,product,number_of_kill,target_reput,ts_point,dialog1,collect_in_ts,required,wear,needed,collect,transmit_gold,go_to,collect_map_entity,use,dialog2,un_know,inspect,win_raid,flower_quest,defeat_enemies")
            .Annotation("Npgsql:Enum:region_type", "en,de,fr,it,pl,es,ru,cs,tr")
            .Annotation("Npgsql:Enum:respawn_type", "default_act1,return_act1,default_act5,return_act5,default_act6,default_act62,default_oasis,act4angel,act4demon")
            .Annotation("Npgsql:Enum:scripted_instance_type", "time_space,raid,raid_act4")
            .Annotation("Npgsql:Enum:skill_kind", "attack,debuff,support,emote")
            .Annotation("Npgsql:Enum:sp_partner_rank", "not_identified_yet,f,e,d,c,b,a,s")
            .Annotation("Npgsql:Enum:specialist_upgrade_material", "none,souls,dragon_parts,dragon_parts_and_shards")
            .Annotation("Npgsql:Enum:static_bonus_type", "bazaar_medal_gold,bazaar_medal_silver,back_pack,pet_basket,pet_back_pack,inventory_ticket_upgrade,cuarry_bank_vip,medal_of_erenia,adventurers_medal,medal_of_friendship,mimis_medal,family_experience_booster")
            .Annotation("Npgsql:Enum:team_blessing_scope", "everywhere,celestial_spire")
            .Annotation("Npgsql:Enum:team_blessing_target", "everyone,character,pet,partner,nos_mates")
            .Annotation("Npgsql:Enum:teleporter_type", "teleporter,teleporter_on_map,teleporter_on_map_after_bar")
            .Annotation("Npgsql:Enum:upgrade_packet_type", "item_to_part,upgrade_item,cellon_item,rarify_item,sum_resistance,upgrade_sp_no_protection,upgrade_item_protected,rarify_item_protected,upgrade_sp_protected,upgrade_sp_protected2,upgrade_sp_chiken,upgrade_sp_pyjama,perfect_sp,upgrade_sp_pirate,upgrade_item_gold_scroll,create_fairy_zenas,create_fairy_erenia,create_fairy_fernon,fusion_item,apply_tattoo")
            .Annotation("Npgsql:Enum:warehouse_type", "warehouse,family_ware_house,pet_warehouse")
            .OldAnnotation("Npgsql:Enum:arena_type", "none,individual,family")
            .OldAnnotation("Npgsql:Enum:audit_log_type", "account_creation,character_creation,email_update")
            .OldAnnotation("Npgsql:Enum:authority_type", "user,moderator,game_master,administrator,root,closed,banned,unconfirmed")
            .OldAnnotation("Npgsql:Enum:b_card_recipient", "none,enemy,caster")
            .OldAnnotation("Npgsql:Enum:bazaar_operation_state", "pending,settled,compensated")
            .OldAnnotation("Npgsql:Enum:bazaar_operation_type", "register,buy,modify,claim")
            .OldAnnotation("Npgsql:Enum:buff_type", "good,neutral,bad")
            .OldAnnotation("Npgsql:Enum:card_kind", "general,magic,toxic,disease")
            .OldAnnotation("Npgsql:Enum:card_trigger", "none,spouse_in_group,arena_revival,low_level_character")
            .OldAnnotation("Npgsql:Enum:character_class_type", "adventurer,swordsman,archer,mage,martial_artist")
            .OldAnnotation("Npgsql:Enum:character_relation_type", "friend,hidden_spouse,spouse,blocked")
            .OldAnnotation("Npgsql:Enum:character_state", "active,inactive")
            .OldAnnotation("Npgsql:Enum:element_type", "neutral,fire,water,light,dark")
            .OldAnnotation("Npgsql:Enum:equipment_type", "main_weapon,armor,hat,gloves,boots,secondary_weapon,necklace,ring,bracelet,mask,fairy,amulet,sp,costume_suit,costume_hat,weapon_skin,wing_skin,mini_pet")
            .OldAnnotation("Npgsql:Enum:faction_type", "neutral,angel,demon")
            .OldAnnotation("Npgsql:Enum:family_authority", "head,assistant,manager,member")
            .OldAnnotation("Npgsql:Enum:family_authority_type", "none,put,all")
            .OldAnnotation("Npgsql:Enum:family_log_type", "daily_message,raid_won,rainbow_battle,family_xp,family_level_up,level_up,item_upgraded,right_changed,authority_changed,family_managed,user_managed,ware_house_added,ware_house_removed")
            .OldAnnotation("Npgsql:Enum:family_member_rank", "nothing,old_uncle,old_aunt,father,mother,uncle,aunt,brother,sister,spouse,brother2,sister2,old_son,old_daugter,middle_son,middle_daughter,young_son,young_daugter,old_little_son,old_little_daughter,little_son,little_daughter,middle_little_son,middle_little_daugter")
            .OldAnnotation("Npgsql:Enum:family_quest_kind", "mission,achievement")
            .OldAnnotation("Npgsql:Enum:family_upgrade_type", "warehouse,member_limit")
            .OldAnnotation("Npgsql:Enum:gender_type", "male,female")
            .OldAnnotation("Npgsql:Enum:hair_color_type", "dark_purple,yellow,blue,purple,orange,brown,green,dark_grey,light_blue,pink_red,light_yellow,light_pink,light_green,light_grey,sky_blue,black,dark_orange,dark_orange_variant2,dark_orange_variant3,dark_orange_variant4,dark_orange_variant5,dark_orange_variant6,light_orange,light_light_orange,light_light_light_orange,light_light_light_light_orange,super_light_orange,dark_yellow,light_light_yellow,kaki_yellow,super_light_yellow,super_light_yellow2,super_light_yellow3,little_dark_yellow,yellow_variant,yellow_variant1,yellow_variant2,yellow_variant3,yellow_variant4,yellow_variant5,yellow_variant6,yellow_variant7,yellow_variant8,yellow_variant9,green_variant,green_variant1,dark_green_variant,green_more_dark_variant,green_variant2,green_variant3,green_variant4,green_variant5,green_variant6,green_variant7,green_variant8,green_variant9,green_variant10,green_variant11,green_variant12,green_variant13,green_variant14,green_variant15,green_variant16,green_variant17,green_variant18,green_variant19,green_variant20,light_blue_variant1,light_blue_variant2,light_blue_variant3,light_blue_variant4,light_blue_variant5,light_blue_variant6,light_blue_variant7,light_blue_variant8,light_blue_variant9,light_blue_variant10,light_blue_variant11,light_blue_variant12,light_blue_variant13,dark_black,light_blue_variant14,light_blue_variant15,light_blue_variant16,light_blue_variant17,blue_variant,blue_variant_dark,blue_variant_dark_dark,blue_variant_dark_dark2,flash_blue,flash_blue_dark,flash_blue_dark2,flash_blue_dark3,flash_blue_dark4,flash_blue_dark5,flash_blue_dark6,flash_blue_dark7,flash_blue_dark8,flash_blue_dark9,white,flash_blue_dark10,flash_blue1,flash_blue2,flash_blue3,flash_blue4,flash_blue5,flash_purple,flash_light_purple,flash_light_purple2,flash_light_purple3,flash_light_purple4,flash_light_purple5,light_purple,purple_variant1,purple_variant2,purple_variant3,purple_variant4,purple_variant5,purple_variant6,purple_variant7,purple_variant8,purple_variant9,purple_variant10,purple_variant11,purple_variant12,purple_variant13,purple_variant14,purple_variant15")
            .OldAnnotation("Npgsql:Enum:hair_style_type", "hair_style_a,hair_style_b,hair_style_c,hair_style_d,no_hair,french_braid,choppy_bangs,savage_choppy_bangs,faux_hawk_undercut,savage_faux_hawk_undercut,jelly_rolls")
            .OldAnnotation("Npgsql:Enum:item_effect_type", "no_effect,teleport,apply_hair_die,refiner,apply_hair_style,restore_dignity,speaker,speech_bubble,apply_card,wig_dye,hair_style_dye,marriage_proposal,holder,medal_of_honour,undefined,gold,sp_charger,passive_skill_book,open_production,mate_capture,miniland_signpost,time_space_stone,dropped_sp_recharger,premium_sp_recharger,crafted_sp_recharger,friendship_wings,medal_of_erenia,adventurers_medal,self_introduction,specialist_medal,medal_of_friendship,mimis_medal,inventory_upgrade,ancelloans_blessing,guardian_angels_blessing,fairy_booster,pet_basket_upgrade,team_stone,raid_seal,simple_raid_box,apply_skin_partner,specialist_skin,suction_funnel,cooking_station,change_faction,permanent_inventory_upgrade,permanent_partner_backpack,permanent_pet_basket,permanent_inventory_ticket_upgrade,inventory_ticket_upgrade,tattoo_pattern,change_specialist_wings,change_gender,point_initialisation,renaming_card,sealed_tarot_card,tarot_card,red_amulet,blue_amulet,reinforcement_amulet,heroic,random_heroic,rarity_increase_amulet,heroic_rarity_increase_amulet,heroic_protection_amulet,family_experience_booster,class_box,attack_amulet,defense_amulet,item_pack,heat_resistance,play_effect,speed_booster,box_effect,vehicle,costume_scroll,sealed_vessel,gold_nos_merchant_upgrade,silver_nos_merchant_upgrade,pet_space_upgrade,pet_backpack_upgrade,cuarry_bank_vip_medal,cuarry_bank_savings_book,shell_identification,shell_option_removal,soul_revival,event_sp_upgrade_scroll,costume_fusion,event_specialist,minigame_durability_coupon,production_coupon,tarot_card_game,perfume,minigame_chest,release_scroll,arena_of_masters_ticket,sound_flower,relict,bandage,angel_base_flag,demon_base_flag,partner_skill_ticket,partner_skill_ticket_all,raid_collect_quest_item,buff_potions,marriage_separation")
            .OldAnnotation("Npgsql:Enum:item_type", "weapon,armor,fashion,jewelery,specialist,box,shell,main,upgrade,production,map,special,potion,event,title,quest1,sell,food,snack,magical,part,teacher,ammo,quest2,house,garden,minigame,terrace,miniland_theme")
            .OldAnnotation("Npgsql:Enum:map_type", "normal,time_space,miniland,raid,arena,land_of_death,act4,radikun_beach,act4raid,act4ship")
            .OldAnnotation("Npgsql:Enum:map_type_type", "act1,act2,act3,act4,act42,act51,act52,act61,act62,act61a,act61d,comet_plain,mine1,mine2,meadow_of_mine,sunny_plain,fernon,fernon_f,cliff,land_of_the_dead,act32,cleft_of_darkness,citadel_angel,citadel_demon,oasis")
            .OldAnnotation("Npgsql:Enum:mate_type", "partner,pet")
            .OldAnnotation("Npgsql:Enum:material_type", "none,cella_powder,soul_gem,complete_soul_gem,dimensional_force,dimensiolith_shard,equipment_protection_scroll,golden_equipment_protection_scroll,angels_feather,full_moon_crystal,green_soul,red_soul,blue_soul,dragon_skin,dragon_blood,dragon_heart,dragon_gem,lower_sp_protection_scroll,higher_sp_protection_scroll,river_sand,small_ruby_of_completion,small_sapphire_of_completion,small_obsidian_of_completion,small_topaz_of_completion,ruby_of_completion,sapphire_of_completion,obsidian_of_completion,topaz_of_completion,seed_of_power,saver,gillion_stone")
            .OldAnnotation("Npgsql:Enum:minigame_type", "quarry,sawmill,firing_range,fishpond,typewriter,memory_table")
            .OldAnnotation("Npgsql:Enum:miniland_state", "open,private,lock")
            .OldAnnotation("Npgsql:Enum:monster_role", "none,onyx_dragon,faction_guardian")
            .OldAnnotation("Npgsql:Enum:monster_type", "unknown,partner,npc,well,portal,boss,elite,peapod,special,gem_space_time")
            .OldAnnotation("Npgsql:Enum:noscore_pocket_type", "equipment,main,etc,miniland,specialist,costume,wear,mount,raid,first_partner_inventory,second_partner_inventory,third_partner_inventory")
            .OldAnnotation("Npgsql:Enum:npc_service", "equipment_upgrade,equipment_rarify,accessory_option,resistance_sum,specialist_card_upgrade,relict_examination,family_manager,specialist_card_perfection,tattoo_application")
            .OldAnnotation("Npgsql:Enum:penalty_type", "muted,banned,block_exp,block_f_exp,block_rep,warning")
            .OldAnnotation("Npgsql:Enum:portal_type", "ts_normal,closed,open,miniland,ts_end,ts_end_closed,exit,exit_closed,raid,effect,blue_raid,dark_raid,time_space,shop_teleport,map_portal")
            .OldAnnotation("Npgsql:Enum:quest_reward_type", "none,gold,gold_per_monster,experience,experience_per_monster,job_experience,consecutive_item,etc_main_item,wear_item,reputation,gold_per_kill,experience_per_kill,job_experience_per_kill,not_repeatable,class_item,hero_experience,level,level_and_job_level")
            .OldAnnotation("Npgsql:Enum:quest_type", "hunt,special_collect,collect_in_raid,brings,capture_without_getting_the_monster,capture,times_space,product,number_of_kill,target_reput,ts_point,dialog1,collect_in_ts,required,wear,needed,collect,transmit_gold,go_to,collect_map_entity,use,dialog2,un_know,inspect,win_raid,flower_quest,defeat_enemies")
            .OldAnnotation("Npgsql:Enum:region_type", "en,de,fr,it,pl,es,ru,cs,tr")
            .OldAnnotation("Npgsql:Enum:respawn_type", "default_act1,return_act1,default_act5,return_act5,default_act6,default_act62,default_oasis,act4angel,act4demon")
            .OldAnnotation("Npgsql:Enum:scripted_instance_type", "time_space,raid,raid_act4")
            .OldAnnotation("Npgsql:Enum:skill_kind", "attack,debuff,support,emote")
            .OldAnnotation("Npgsql:Enum:sp_partner_rank", "not_identified_yet,f,e,d,c,b,a,s")
            .OldAnnotation("Npgsql:Enum:specialist_upgrade_material", "none,souls,dragon_parts,dragon_parts_and_shards")
            .OldAnnotation("Npgsql:Enum:static_bonus_type", "bazaar_medal_gold,bazaar_medal_silver,back_pack,pet_basket,pet_back_pack,inventory_ticket_upgrade,cuarry_bank_vip,medal_of_erenia,adventurers_medal,medal_of_friendship,mimis_medal,family_experience_booster")
            .OldAnnotation("Npgsql:Enum:teleporter_type", "teleporter,teleporter_on_map,teleporter_on_map_after_bar")
            .OldAnnotation("Npgsql:Enum:upgrade_packet_type", "item_to_part,upgrade_item,cellon_item,rarify_item,sum_resistance,upgrade_sp_no_protection,upgrade_item_protected,rarify_item_protected,upgrade_sp_protected,upgrade_sp_protected2,upgrade_sp_chiken,upgrade_sp_pyjama,perfect_sp,upgrade_sp_pirate,upgrade_item_gold_scroll,create_fairy_zenas,create_fairy_erenia,create_fairy_fernon,fusion_item,apply_tattoo")
            .OldAnnotation("Npgsql:Enum:warehouse_type", "warehouse,family_ware_house,pet_warehouse");

        migrationBuilder.CreateTable(
            name: "TeamBlessing",
            columns: table => new
            {
                TeamBlessingId = table.Column<short>(type: "smallint", nullable: false),
                CardId = table.Column<short>(type: "smallint", nullable: false),
                Scope = table.Column<byte>(type: "smallint", nullable: false),
                Target = table.Column<byte>(type: "smallint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TeamBlessing", x => x.TeamBlessingId);
                table.ForeignKey(
                    name: "FK_TeamBlessing_Card_CardId",
                    column: x => x.CardId,
                    principalTable: "Card",
                    principalColumn: "CardId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TeamBlessingMember",
            columns: table => new
            {
                TeamBlessingMemberId = table.Column<int>(type: "integer", nullable: false),
                TeamBlessingId = table.Column<short>(type: "smallint", nullable: false),
                NpcMonsterVNum = table.Column<short>(type: "smallint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TeamBlessingMember", x => x.TeamBlessingMemberId);
                table.ForeignKey(
                    name: "FK_TeamBlessingMember_NpcMonster_NpcMonsterVNum",
                    column: x => x.NpcMonsterVNum,
                    principalTable: "NpcMonster",
                    principalColumn: "NpcMonsterVNum",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TeamBlessingMember_TeamBlessing_TeamBlessingId",
                    column: x => x.TeamBlessingId,
                    principalTable: "TeamBlessing",
                    principalColumn: "TeamBlessingId",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_TeamBlessing_CardId",
            table: "TeamBlessing",
            column: "CardId");

        migrationBuilder.CreateIndex(
            name: "IX_TeamBlessingMember_NpcMonsterVNum",
            table: "TeamBlessingMember",
            column: "NpcMonsterVNum");

        migrationBuilder.CreateIndex(
            name: "IX_TeamBlessingMember_TeamBlessingId",
            table: "TeamBlessingMember",
            column: "TeamBlessingId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "TeamBlessingMember");

        migrationBuilder.DropTable(
            name: "TeamBlessing");

        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:Enum:arena_type", "none,individual,family")
            .Annotation("Npgsql:Enum:audit_log_type", "account_creation,character_creation,email_update")
            .Annotation("Npgsql:Enum:authority_type", "user,moderator,game_master,administrator,root,closed,banned,unconfirmed")
            .Annotation("Npgsql:Enum:b_card_recipient", "none,enemy,caster")
            .Annotation("Npgsql:Enum:bazaar_operation_state", "pending,settled,compensated")
            .Annotation("Npgsql:Enum:bazaar_operation_type", "register,buy,modify,claim")
            .Annotation("Npgsql:Enum:buff_type", "good,neutral,bad")
            .Annotation("Npgsql:Enum:card_kind", "general,magic,toxic,disease")
            .Annotation("Npgsql:Enum:card_trigger", "none,spouse_in_group,arena_revival,low_level_character")
            .Annotation("Npgsql:Enum:character_class_type", "adventurer,swordsman,archer,mage,martial_artist")
            .Annotation("Npgsql:Enum:character_relation_type", "friend,hidden_spouse,spouse,blocked")
            .Annotation("Npgsql:Enum:character_state", "active,inactive")
            .Annotation("Npgsql:Enum:element_type", "neutral,fire,water,light,dark")
            .Annotation("Npgsql:Enum:equipment_type", "main_weapon,armor,hat,gloves,boots,secondary_weapon,necklace,ring,bracelet,mask,fairy,amulet,sp,costume_suit,costume_hat,weapon_skin,wing_skin,mini_pet")
            .Annotation("Npgsql:Enum:faction_type", "neutral,angel,demon")
            .Annotation("Npgsql:Enum:family_authority", "head,assistant,manager,member")
            .Annotation("Npgsql:Enum:family_authority_type", "none,put,all")
            .Annotation("Npgsql:Enum:family_log_type", "daily_message,raid_won,rainbow_battle,family_xp,family_level_up,level_up,item_upgraded,right_changed,authority_changed,family_managed,user_managed,ware_house_added,ware_house_removed")
            .Annotation("Npgsql:Enum:family_member_rank", "nothing,old_uncle,old_aunt,father,mother,uncle,aunt,brother,sister,spouse,brother2,sister2,old_son,old_daugter,middle_son,middle_daughter,young_son,young_daugter,old_little_son,old_little_daughter,little_son,little_daughter,middle_little_son,middle_little_daugter")
            .Annotation("Npgsql:Enum:family_quest_kind", "mission,achievement")
            .Annotation("Npgsql:Enum:family_upgrade_type", "warehouse,member_limit")
            .Annotation("Npgsql:Enum:gender_type", "male,female")
            .Annotation("Npgsql:Enum:hair_color_type", "dark_purple,yellow,blue,purple,orange,brown,green,dark_grey,light_blue,pink_red,light_yellow,light_pink,light_green,light_grey,sky_blue,black,dark_orange,dark_orange_variant2,dark_orange_variant3,dark_orange_variant4,dark_orange_variant5,dark_orange_variant6,light_orange,light_light_orange,light_light_light_orange,light_light_light_light_orange,super_light_orange,dark_yellow,light_light_yellow,kaki_yellow,super_light_yellow,super_light_yellow2,super_light_yellow3,little_dark_yellow,yellow_variant,yellow_variant1,yellow_variant2,yellow_variant3,yellow_variant4,yellow_variant5,yellow_variant6,yellow_variant7,yellow_variant8,yellow_variant9,green_variant,green_variant1,dark_green_variant,green_more_dark_variant,green_variant2,green_variant3,green_variant4,green_variant5,green_variant6,green_variant7,green_variant8,green_variant9,green_variant10,green_variant11,green_variant12,green_variant13,green_variant14,green_variant15,green_variant16,green_variant17,green_variant18,green_variant19,green_variant20,light_blue_variant1,light_blue_variant2,light_blue_variant3,light_blue_variant4,light_blue_variant5,light_blue_variant6,light_blue_variant7,light_blue_variant8,light_blue_variant9,light_blue_variant10,light_blue_variant11,light_blue_variant12,light_blue_variant13,dark_black,light_blue_variant14,light_blue_variant15,light_blue_variant16,light_blue_variant17,blue_variant,blue_variant_dark,blue_variant_dark_dark,blue_variant_dark_dark2,flash_blue,flash_blue_dark,flash_blue_dark2,flash_blue_dark3,flash_blue_dark4,flash_blue_dark5,flash_blue_dark6,flash_blue_dark7,flash_blue_dark8,flash_blue_dark9,white,flash_blue_dark10,flash_blue1,flash_blue2,flash_blue3,flash_blue4,flash_blue5,flash_purple,flash_light_purple,flash_light_purple2,flash_light_purple3,flash_light_purple4,flash_light_purple5,light_purple,purple_variant1,purple_variant2,purple_variant3,purple_variant4,purple_variant5,purple_variant6,purple_variant7,purple_variant8,purple_variant9,purple_variant10,purple_variant11,purple_variant12,purple_variant13,purple_variant14,purple_variant15")
            .Annotation("Npgsql:Enum:hair_style_type", "hair_style_a,hair_style_b,hair_style_c,hair_style_d,no_hair,french_braid,choppy_bangs,savage_choppy_bangs,faux_hawk_undercut,savage_faux_hawk_undercut,jelly_rolls")
            .Annotation("Npgsql:Enum:item_effect_type", "no_effect,teleport,apply_hair_die,refiner,apply_hair_style,restore_dignity,speaker,speech_bubble,apply_card,wig_dye,hair_style_dye,marriage_proposal,holder,medal_of_honour,undefined,gold,sp_charger,passive_skill_book,open_production,mate_capture,miniland_signpost,time_space_stone,dropped_sp_recharger,premium_sp_recharger,crafted_sp_recharger,friendship_wings,medal_of_erenia,adventurers_medal,self_introduction,specialist_medal,medal_of_friendship,mimis_medal,inventory_upgrade,ancelloans_blessing,guardian_angels_blessing,fairy_booster,pet_basket_upgrade,team_stone,raid_seal,simple_raid_box,apply_skin_partner,specialist_skin,suction_funnel,cooking_station,change_faction,permanent_inventory_upgrade,permanent_partner_backpack,permanent_pet_basket,permanent_inventory_ticket_upgrade,inventory_ticket_upgrade,tattoo_pattern,change_specialist_wings,change_gender,point_initialisation,renaming_card,sealed_tarot_card,tarot_card,red_amulet,blue_amulet,reinforcement_amulet,heroic,random_heroic,rarity_increase_amulet,heroic_rarity_increase_amulet,heroic_protection_amulet,family_experience_booster,class_box,attack_amulet,defense_amulet,item_pack,heat_resistance,play_effect,speed_booster,box_effect,vehicle,costume_scroll,sealed_vessel,gold_nos_merchant_upgrade,silver_nos_merchant_upgrade,pet_space_upgrade,pet_backpack_upgrade,cuarry_bank_vip_medal,cuarry_bank_savings_book,shell_identification,shell_option_removal,soul_revival,event_sp_upgrade_scroll,costume_fusion,event_specialist,minigame_durability_coupon,production_coupon,tarot_card_game,perfume,minigame_chest,release_scroll,arena_of_masters_ticket,sound_flower,relict,bandage,angel_base_flag,demon_base_flag,partner_skill_ticket,partner_skill_ticket_all,raid_collect_quest_item,buff_potions,marriage_separation")
            .Annotation("Npgsql:Enum:item_type", "weapon,armor,fashion,jewelery,specialist,box,shell,main,upgrade,production,map,special,potion,event,title,quest1,sell,food,snack,magical,part,teacher,ammo,quest2,house,garden,minigame,terrace,miniland_theme")
            .Annotation("Npgsql:Enum:map_type", "normal,time_space,miniland,raid,arena,land_of_death,act4,radikun_beach,act4raid,act4ship")
            .Annotation("Npgsql:Enum:map_type_type", "act1,act2,act3,act4,act42,act51,act52,act61,act62,act61a,act61d,comet_plain,mine1,mine2,meadow_of_mine,sunny_plain,fernon,fernon_f,cliff,land_of_the_dead,act32,cleft_of_darkness,citadel_angel,citadel_demon,oasis")
            .Annotation("Npgsql:Enum:mate_type", "partner,pet")
            .Annotation("Npgsql:Enum:material_type", "none,cella_powder,soul_gem,complete_soul_gem,dimensional_force,dimensiolith_shard,equipment_protection_scroll,golden_equipment_protection_scroll,angels_feather,full_moon_crystal,green_soul,red_soul,blue_soul,dragon_skin,dragon_blood,dragon_heart,dragon_gem,lower_sp_protection_scroll,higher_sp_protection_scroll,river_sand,small_ruby_of_completion,small_sapphire_of_completion,small_obsidian_of_completion,small_topaz_of_completion,ruby_of_completion,sapphire_of_completion,obsidian_of_completion,topaz_of_completion,seed_of_power,saver,gillion_stone")
            .Annotation("Npgsql:Enum:minigame_type", "quarry,sawmill,firing_range,fishpond,typewriter,memory_table")
            .Annotation("Npgsql:Enum:miniland_state", "open,private,lock")
            .Annotation("Npgsql:Enum:monster_role", "none,onyx_dragon,faction_guardian")
            .Annotation("Npgsql:Enum:monster_type", "unknown,partner,npc,well,portal,boss,elite,peapod,special,gem_space_time")
            .Annotation("Npgsql:Enum:noscore_pocket_type", "equipment,main,etc,miniland,specialist,costume,wear,mount,raid,first_partner_inventory,second_partner_inventory,third_partner_inventory")
            .Annotation("Npgsql:Enum:npc_service", "equipment_upgrade,equipment_rarify,accessory_option,resistance_sum,specialist_card_upgrade,relict_examination,family_manager,specialist_card_perfection,tattoo_application")
            .Annotation("Npgsql:Enum:penalty_type", "muted,banned,block_exp,block_f_exp,block_rep,warning")
            .Annotation("Npgsql:Enum:portal_type", "ts_normal,closed,open,miniland,ts_end,ts_end_closed,exit,exit_closed,raid,effect,blue_raid,dark_raid,time_space,shop_teleport,map_portal")
            .Annotation("Npgsql:Enum:quest_reward_type", "none,gold,gold_per_monster,experience,experience_per_monster,job_experience,consecutive_item,etc_main_item,wear_item,reputation,gold_per_kill,experience_per_kill,job_experience_per_kill,not_repeatable,class_item,hero_experience,level,level_and_job_level")
            .Annotation("Npgsql:Enum:quest_type", "hunt,special_collect,collect_in_raid,brings,capture_without_getting_the_monster,capture,times_space,product,number_of_kill,target_reput,ts_point,dialog1,collect_in_ts,required,wear,needed,collect,transmit_gold,go_to,collect_map_entity,use,dialog2,un_know,inspect,win_raid,flower_quest,defeat_enemies")
            .Annotation("Npgsql:Enum:region_type", "en,de,fr,it,pl,es,ru,cs,tr")
            .Annotation("Npgsql:Enum:respawn_type", "default_act1,return_act1,default_act5,return_act5,default_act6,default_act62,default_oasis,act4angel,act4demon")
            .Annotation("Npgsql:Enum:scripted_instance_type", "time_space,raid,raid_act4")
            .Annotation("Npgsql:Enum:skill_kind", "attack,debuff,support,emote")
            .Annotation("Npgsql:Enum:sp_partner_rank", "not_identified_yet,f,e,d,c,b,a,s")
            .Annotation("Npgsql:Enum:specialist_upgrade_material", "none,souls,dragon_parts,dragon_parts_and_shards")
            .Annotation("Npgsql:Enum:static_bonus_type", "bazaar_medal_gold,bazaar_medal_silver,back_pack,pet_basket,pet_back_pack,inventory_ticket_upgrade,cuarry_bank_vip,medal_of_erenia,adventurers_medal,medal_of_friendship,mimis_medal,family_experience_booster")
            .Annotation("Npgsql:Enum:teleporter_type", "teleporter,teleporter_on_map,teleporter_on_map_after_bar")
            .Annotation("Npgsql:Enum:upgrade_packet_type", "item_to_part,upgrade_item,cellon_item,rarify_item,sum_resistance,upgrade_sp_no_protection,upgrade_item_protected,rarify_item_protected,upgrade_sp_protected,upgrade_sp_protected2,upgrade_sp_chiken,upgrade_sp_pyjama,perfect_sp,upgrade_sp_pirate,upgrade_item_gold_scroll,create_fairy_zenas,create_fairy_erenia,create_fairy_fernon,fusion_item,apply_tattoo")
            .Annotation("Npgsql:Enum:warehouse_type", "warehouse,family_ware_house,pet_warehouse")
            .OldAnnotation("Npgsql:Enum:arena_type", "none,individual,family")
            .OldAnnotation("Npgsql:Enum:audit_log_type", "account_creation,character_creation,email_update")
            .OldAnnotation("Npgsql:Enum:authority_type", "user,moderator,game_master,administrator,root,closed,banned,unconfirmed")
            .OldAnnotation("Npgsql:Enum:b_card_recipient", "none,enemy,caster")
            .OldAnnotation("Npgsql:Enum:bazaar_operation_state", "pending,settled,compensated")
            .OldAnnotation("Npgsql:Enum:bazaar_operation_type", "register,buy,modify,claim")
            .OldAnnotation("Npgsql:Enum:buff_type", "good,neutral,bad")
            .OldAnnotation("Npgsql:Enum:card_kind", "general,magic,toxic,disease")
            .OldAnnotation("Npgsql:Enum:card_trigger", "none,spouse_in_group,arena_revival,low_level_character")
            .OldAnnotation("Npgsql:Enum:character_class_type", "adventurer,swordsman,archer,mage,martial_artist")
            .OldAnnotation("Npgsql:Enum:character_relation_type", "friend,hidden_spouse,spouse,blocked")
            .OldAnnotation("Npgsql:Enum:character_state", "active,inactive")
            .OldAnnotation("Npgsql:Enum:element_type", "neutral,fire,water,light,dark")
            .OldAnnotation("Npgsql:Enum:equipment_type", "main_weapon,armor,hat,gloves,boots,secondary_weapon,necklace,ring,bracelet,mask,fairy,amulet,sp,costume_suit,costume_hat,weapon_skin,wing_skin,mini_pet")
            .OldAnnotation("Npgsql:Enum:faction_type", "neutral,angel,demon")
            .OldAnnotation("Npgsql:Enum:family_authority", "head,assistant,manager,member")
            .OldAnnotation("Npgsql:Enum:family_authority_type", "none,put,all")
            .OldAnnotation("Npgsql:Enum:family_log_type", "daily_message,raid_won,rainbow_battle,family_xp,family_level_up,level_up,item_upgraded,right_changed,authority_changed,family_managed,user_managed,ware_house_added,ware_house_removed")
            .OldAnnotation("Npgsql:Enum:family_member_rank", "nothing,old_uncle,old_aunt,father,mother,uncle,aunt,brother,sister,spouse,brother2,sister2,old_son,old_daugter,middle_son,middle_daughter,young_son,young_daugter,old_little_son,old_little_daughter,little_son,little_daughter,middle_little_son,middle_little_daugter")
            .OldAnnotation("Npgsql:Enum:family_quest_kind", "mission,achievement")
            .OldAnnotation("Npgsql:Enum:family_upgrade_type", "warehouse,member_limit")
            .OldAnnotation("Npgsql:Enum:gender_type", "male,female")
            .OldAnnotation("Npgsql:Enum:hair_color_type", "dark_purple,yellow,blue,purple,orange,brown,green,dark_grey,light_blue,pink_red,light_yellow,light_pink,light_green,light_grey,sky_blue,black,dark_orange,dark_orange_variant2,dark_orange_variant3,dark_orange_variant4,dark_orange_variant5,dark_orange_variant6,light_orange,light_light_orange,light_light_light_orange,light_light_light_light_orange,super_light_orange,dark_yellow,light_light_yellow,kaki_yellow,super_light_yellow,super_light_yellow2,super_light_yellow3,little_dark_yellow,yellow_variant,yellow_variant1,yellow_variant2,yellow_variant3,yellow_variant4,yellow_variant5,yellow_variant6,yellow_variant7,yellow_variant8,yellow_variant9,green_variant,green_variant1,dark_green_variant,green_more_dark_variant,green_variant2,green_variant3,green_variant4,green_variant5,green_variant6,green_variant7,green_variant8,green_variant9,green_variant10,green_variant11,green_variant12,green_variant13,green_variant14,green_variant15,green_variant16,green_variant17,green_variant18,green_variant19,green_variant20,light_blue_variant1,light_blue_variant2,light_blue_variant3,light_blue_variant4,light_blue_variant5,light_blue_variant6,light_blue_variant7,light_blue_variant8,light_blue_variant9,light_blue_variant10,light_blue_variant11,light_blue_variant12,light_blue_variant13,dark_black,light_blue_variant14,light_blue_variant15,light_blue_variant16,light_blue_variant17,blue_variant,blue_variant_dark,blue_variant_dark_dark,blue_variant_dark_dark2,flash_blue,flash_blue_dark,flash_blue_dark2,flash_blue_dark3,flash_blue_dark4,flash_blue_dark5,flash_blue_dark6,flash_blue_dark7,flash_blue_dark8,flash_blue_dark9,white,flash_blue_dark10,flash_blue1,flash_blue2,flash_blue3,flash_blue4,flash_blue5,flash_purple,flash_light_purple,flash_light_purple2,flash_light_purple3,flash_light_purple4,flash_light_purple5,light_purple,purple_variant1,purple_variant2,purple_variant3,purple_variant4,purple_variant5,purple_variant6,purple_variant7,purple_variant8,purple_variant9,purple_variant10,purple_variant11,purple_variant12,purple_variant13,purple_variant14,purple_variant15")
            .OldAnnotation("Npgsql:Enum:hair_style_type", "hair_style_a,hair_style_b,hair_style_c,hair_style_d,no_hair,french_braid,choppy_bangs,savage_choppy_bangs,faux_hawk_undercut,savage_faux_hawk_undercut,jelly_rolls")
            .OldAnnotation("Npgsql:Enum:item_effect_type", "no_effect,teleport,apply_hair_die,refiner,apply_hair_style,restore_dignity,speaker,speech_bubble,apply_card,wig_dye,hair_style_dye,marriage_proposal,holder,medal_of_honour,undefined,gold,sp_charger,passive_skill_book,open_production,mate_capture,miniland_signpost,time_space_stone,dropped_sp_recharger,premium_sp_recharger,crafted_sp_recharger,friendship_wings,medal_of_erenia,adventurers_medal,self_introduction,specialist_medal,medal_of_friendship,mimis_medal,inventory_upgrade,ancelloans_blessing,guardian_angels_blessing,fairy_booster,pet_basket_upgrade,team_stone,raid_seal,simple_raid_box,apply_skin_partner,specialist_skin,suction_funnel,cooking_station,change_faction,permanent_inventory_upgrade,permanent_partner_backpack,permanent_pet_basket,permanent_inventory_ticket_upgrade,inventory_ticket_upgrade,tattoo_pattern,change_specialist_wings,change_gender,point_initialisation,renaming_card,sealed_tarot_card,tarot_card,red_amulet,blue_amulet,reinforcement_amulet,heroic,random_heroic,rarity_increase_amulet,heroic_rarity_increase_amulet,heroic_protection_amulet,family_experience_booster,class_box,attack_amulet,defense_amulet,item_pack,heat_resistance,play_effect,speed_booster,box_effect,vehicle,costume_scroll,sealed_vessel,gold_nos_merchant_upgrade,silver_nos_merchant_upgrade,pet_space_upgrade,pet_backpack_upgrade,cuarry_bank_vip_medal,cuarry_bank_savings_book,shell_identification,shell_option_removal,soul_revival,event_sp_upgrade_scroll,costume_fusion,event_specialist,minigame_durability_coupon,production_coupon,tarot_card_game,perfume,minigame_chest,release_scroll,arena_of_masters_ticket,sound_flower,relict,bandage,angel_base_flag,demon_base_flag,partner_skill_ticket,partner_skill_ticket_all,raid_collect_quest_item,buff_potions,marriage_separation")
            .OldAnnotation("Npgsql:Enum:item_type", "weapon,armor,fashion,jewelery,specialist,box,shell,main,upgrade,production,map,special,potion,event,title,quest1,sell,food,snack,magical,part,teacher,ammo,quest2,house,garden,minigame,terrace,miniland_theme")
            .OldAnnotation("Npgsql:Enum:map_type", "normal,time_space,miniland,raid,arena,land_of_death,act4,radikun_beach,act4raid,act4ship")
            .OldAnnotation("Npgsql:Enum:map_type_type", "act1,act2,act3,act4,act42,act51,act52,act61,act62,act61a,act61d,comet_plain,mine1,mine2,meadow_of_mine,sunny_plain,fernon,fernon_f,cliff,land_of_the_dead,act32,cleft_of_darkness,citadel_angel,citadel_demon,oasis,celestial_spire")
            .OldAnnotation("Npgsql:Enum:mate_type", "partner,pet")
            .OldAnnotation("Npgsql:Enum:material_type", "none,cella_powder,soul_gem,complete_soul_gem,dimensional_force,dimensiolith_shard,equipment_protection_scroll,golden_equipment_protection_scroll,angels_feather,full_moon_crystal,green_soul,red_soul,blue_soul,dragon_skin,dragon_blood,dragon_heart,dragon_gem,lower_sp_protection_scroll,higher_sp_protection_scroll,river_sand,small_ruby_of_completion,small_sapphire_of_completion,small_obsidian_of_completion,small_topaz_of_completion,ruby_of_completion,sapphire_of_completion,obsidian_of_completion,topaz_of_completion,seed_of_power,saver,gillion_stone")
            .OldAnnotation("Npgsql:Enum:minigame_type", "quarry,sawmill,firing_range,fishpond,typewriter,memory_table")
            .OldAnnotation("Npgsql:Enum:miniland_state", "open,private,lock")
            .OldAnnotation("Npgsql:Enum:monster_role", "none,onyx_dragon,faction_guardian")
            .OldAnnotation("Npgsql:Enum:monster_type", "unknown,partner,npc,well,portal,boss,elite,peapod,special,gem_space_time")
            .OldAnnotation("Npgsql:Enum:noscore_pocket_type", "equipment,main,etc,miniland,specialist,costume,wear,mount,raid,first_partner_inventory,second_partner_inventory,third_partner_inventory")
            .OldAnnotation("Npgsql:Enum:npc_service", "equipment_upgrade,equipment_rarify,accessory_option,resistance_sum,specialist_card_upgrade,relict_examination,family_manager,specialist_card_perfection,tattoo_application")
            .OldAnnotation("Npgsql:Enum:penalty_type", "muted,banned,block_exp,block_f_exp,block_rep,warning")
            .OldAnnotation("Npgsql:Enum:portal_type", "ts_normal,closed,open,miniland,ts_end,ts_end_closed,exit,exit_closed,raid,effect,blue_raid,dark_raid,time_space,shop_teleport,map_portal")
            .OldAnnotation("Npgsql:Enum:quest_reward_type", "none,gold,gold_per_monster,experience,experience_per_monster,job_experience,consecutive_item,etc_main_item,wear_item,reputation,gold_per_kill,experience_per_kill,job_experience_per_kill,not_repeatable,class_item,hero_experience,level,level_and_job_level")
            .OldAnnotation("Npgsql:Enum:quest_type", "hunt,special_collect,collect_in_raid,brings,capture_without_getting_the_monster,capture,times_space,product,number_of_kill,target_reput,ts_point,dialog1,collect_in_ts,required,wear,needed,collect,transmit_gold,go_to,collect_map_entity,use,dialog2,un_know,inspect,win_raid,flower_quest,defeat_enemies")
            .OldAnnotation("Npgsql:Enum:region_type", "en,de,fr,it,pl,es,ru,cs,tr")
            .OldAnnotation("Npgsql:Enum:respawn_type", "default_act1,return_act1,default_act5,return_act5,default_act6,default_act62,default_oasis,act4angel,act4demon")
            .OldAnnotation("Npgsql:Enum:scripted_instance_type", "time_space,raid,raid_act4")
            .OldAnnotation("Npgsql:Enum:skill_kind", "attack,debuff,support,emote")
            .OldAnnotation("Npgsql:Enum:sp_partner_rank", "not_identified_yet,f,e,d,c,b,a,s")
            .OldAnnotation("Npgsql:Enum:specialist_upgrade_material", "none,souls,dragon_parts,dragon_parts_and_shards")
            .OldAnnotation("Npgsql:Enum:static_bonus_type", "bazaar_medal_gold,bazaar_medal_silver,back_pack,pet_basket,pet_back_pack,inventory_ticket_upgrade,cuarry_bank_vip,medal_of_erenia,adventurers_medal,medal_of_friendship,mimis_medal,family_experience_booster")
            .OldAnnotation("Npgsql:Enum:team_blessing_scope", "everywhere,celestial_spire")
            .OldAnnotation("Npgsql:Enum:team_blessing_target", "everyone,character,pet,partner,nos_mates")
            .OldAnnotation("Npgsql:Enum:teleporter_type", "teleporter,teleporter_on_map,teleporter_on_map_after_bar")
            .OldAnnotation("Npgsql:Enum:upgrade_packet_type", "item_to_part,upgrade_item,cellon_item,rarify_item,sum_resistance,upgrade_sp_no_protection,upgrade_item_protected,rarify_item_protected,upgrade_sp_protected,upgrade_sp_protected2,upgrade_sp_chiken,upgrade_sp_pyjama,perfect_sp,upgrade_sp_pirate,upgrade_item_gold_scroll,create_fairy_zenas,create_fairy_erenia,create_fairy_fernon,fusion_item,apply_tattoo")
            .OldAnnotation("Npgsql:Enum:warehouse_type", "warehouse,family_ware_house,pet_warehouse");
    }
}
