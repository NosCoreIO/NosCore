using Microsoft.EntityFrameworkCore.Migrations;
using NodaTime;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace NosCore.Database.Migrations;

/// <inheritdoc />
public partial class _20261226024330_MonthlyRankings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:Enum:act4war_mode", "gathering,guardian,raid_open")
            .Annotation("Npgsql:Enum:arena_type", "none,individual,family")
            .Annotation("Npgsql:Enum:attack_type", "melee,ranged,magical")
            .Annotation("Npgsql:Enum:authority_type", "user,moderator,game_master,administrator,root,closed,banned,unconfirmed")
            .Annotation("Npgsql:Enum:b_card_recipient", "none,enemy,caster")
            .Annotation("Npgsql:Enum:buff_type", "good,neutral,bad")
            .Annotation("Npgsql:Enum:card_kind", "general,magic,toxic,disease")
            .Annotation("Npgsql:Enum:card_trigger", "none,spouse_in_group,arena_revival,low_level_character,mission_ended,low_champion_level_character,blow_absorbed")
            .Annotation("Npgsql:Enum:character_class_type", "adventurer,swordsman,archer,mage,martial_artist")
            .Annotation("Npgsql:Enum:character_ranking_type", "popularity,reputation,combat_points")
            .Annotation("Npgsql:Enum:character_relation_type", "friend,hidden_spouse,spouse,blocked")
            .Annotation("Npgsql:Enum:character_state", "active,inactive")
            .Annotation("Npgsql:Enum:debuff_family", "none,bleeding,blackout,freeze")
            .Annotation("Npgsql:Enum:element_type", "neutral,fire,water,light,dark")
            .Annotation("Npgsql:Enum:equipment_type", "main_weapon,armor,hat,gloves,boots,secondary_weapon,necklace,ring,bracelet,mask,fairy,amulet,sp,costume_suit,costume_hat,weapon_skin,wing_skin,mini_pet")
            .Annotation("Npgsql:Enum:faction_type", "neutral,angel,demon")
            .Annotation("Npgsql:Enum:family_authority", "head,assistant,manager,member")
            .Annotation("Npgsql:Enum:family_authority_type", "none,put,all")
            .Annotation("Npgsql:Enum:family_log_type", "daily_message,raid_won,rainbow_battle,family_xp,family_level_up,level_up,item_upgraded,right_changed,authority_changed,family_managed,user_managed,ware_house_added,ware_house_removed,champion_level_up,mission_completed")
            .Annotation("Npgsql:Enum:family_member_rank", "nothing,old_uncle,old_aunt,father,mother,uncle,aunt,brother,sister,spouse,brother2,sister2,old_son,old_daugter,middle_son,middle_daughter,young_son,young_daugter,old_little_son,old_little_daughter,little_son,little_daughter,middle_little_son,middle_little_daugter")
            .Annotation("Npgsql:Enum:family_quest_kind", "mission,achievement")
            .Annotation("Npgsql:Enum:family_upgrade_type", "attack_and_defence,food_and_snacks,teleport_cost,potions,warehouse,member_limit")
            .Annotation("Npgsql:Enum:gender_type", "male,female")
            .Annotation("Npgsql:Enum:hair_color_type", "dark_purple,yellow,blue,purple,orange,brown,green,dark_grey,light_blue,pink_red,light_yellow,light_pink,light_green,light_grey,sky_blue,black,dark_orange,dark_orange_variant2,dark_orange_variant3,dark_orange_variant4,dark_orange_variant5,dark_orange_variant6,light_orange,light_light_orange,light_light_light_orange,light_light_light_light_orange,super_light_orange,dark_yellow,light_light_yellow,kaki_yellow,super_light_yellow,super_light_yellow2,super_light_yellow3,little_dark_yellow,yellow_variant,yellow_variant1,yellow_variant2,yellow_variant3,yellow_variant4,yellow_variant5,yellow_variant6,yellow_variant7,yellow_variant8,yellow_variant9,green_variant,green_variant1,dark_green_variant,green_more_dark_variant,green_variant2,green_variant3,green_variant4,green_variant5,green_variant6,green_variant7,green_variant8,green_variant9,green_variant10,green_variant11,green_variant12,green_variant13,green_variant14,green_variant15,green_variant16,green_variant17,green_variant18,green_variant19,green_variant20,light_blue_variant1,light_blue_variant2,light_blue_variant3,light_blue_variant4,light_blue_variant5,light_blue_variant6,light_blue_variant7,light_blue_variant8,light_blue_variant9,light_blue_variant10,light_blue_variant11,light_blue_variant12,light_blue_variant13,dark_black,light_blue_variant14,light_blue_variant15,light_blue_variant16,light_blue_variant17,blue_variant,blue_variant_dark,blue_variant_dark_dark,blue_variant_dark_dark2,flash_blue,flash_blue_dark,flash_blue_dark2,flash_blue_dark3,flash_blue_dark4,flash_blue_dark5,flash_blue_dark6,flash_blue_dark7,flash_blue_dark8,flash_blue_dark9,white,flash_blue_dark10,flash_blue1,flash_blue2,flash_blue3,flash_blue4,flash_blue5,flash_purple,flash_light_purple,flash_light_purple2,flash_light_purple3,flash_light_purple4,flash_light_purple5,light_purple,purple_variant1,purple_variant2,purple_variant3,purple_variant4,purple_variant5,purple_variant6,purple_variant7,purple_variant8,purple_variant9,purple_variant10,purple_variant11,purple_variant12,purple_variant13,purple_variant14,purple_variant15")
            .Annotation("Npgsql:Enum:hair_style_type", "hair_style_a,hair_style_b,hair_style_c,hair_style_d,no_hair,french_braid,choppy_bangs,savage_choppy_bangs,faux_hawk_undercut,savage_faux_hawk_undercut,jelly_rolls")
            .Annotation("Npgsql:Enum:item_effect_type", "no_effect,teleport,dowsing_rod,apply_hair_die,refiner,apply_hair_style,pick_up_b_cards,restore_dignity,speaker,speech_bubble,apply_card,wig_dye,hair_style_dye,marriage_proposal,undefined,medal_of_honour,holder,gold,sp_charger,passive_skill_book,mate_capture,open_production,miniland_signpost,time_space_stone,dropped_sp_recharger,premium_sp_recharger,crafted_sp_recharger,friendship_wings,medal_of_erenia,adventurers_medal,self_introduction,specialist_medal,medal_of_friendship,mimis_medal,inventory_upgrade,ancelloans_blessing,erenias_blessing,guardian_angels_blessing,fairy_booster,pet_basket_upgrade,team_stone,raid_seal,simple_raid_box,apply_skin_partner,specialist_skin,legendary_raid_box,phenomenal_raid_box,legendary_hardcore_act4raid_box,phenomenal_hardcore_act4raid_box,legendary_act4raid_box,suction_funnel,cooking_station,change_faction,permanent_inventory_upgrade,permanent_partner_backpack,permanent_pet_basket,permanent_inventory_ticket_upgrade,inventory_ticket_upgrade,tattoo_pattern,raid_inventory_upgrade,change_specialist_wings,change_gender,point_initialisation,renaming_card,weapon_betting_protection_amulet,armor_betting_protection_amulet,weapon_reinforcement_amulet,armor_reinforcement_amulet,sealed_tarot_card,tarot_card,red_amulet,blue_amulet,reinforcement_amulet,heroic,random_heroic,rarity_increase_amulet,heroic_rarity_increase_amulet,heroic_protection_amulet,family_experience_booster,class_box,hidden_time_space_stone,attack_amulet,defense_amulet,item_pack,heat_resistance,play_effect,speed_booster,box_effect,vehicle,costume_scroll,sealed_vessel,gold_nos_merchant_upgrade,silver_nos_merchant_upgrade,pet_space_upgrade,pet_backpack_upgrade,cuarry_bank_vip_medal,cuarry_bank_savings_book,shell_identification,shell_option_removal,soul_revival,event_sp_upgrade_scroll,costume_fusion,event_specialist,minigame_durability_coupon,production_coupon,tarot_card_game,perfume,minigame_chest,release_scroll,arena_of_masters_ticket,sound_flower,relict,bandage,angel_base_flag,demon_base_flag,partner_skill_ticket,partner_skill_ticket_all,partner_slot_expansion,tattoo_safeguard_scroll,loa_switch_crystal,tattoo_switch_scroll,random_tattoo_switch_scroll,pet_guardian_angel,partner_guardian_angel,fairy_protection_scroll,fairy_converter,fairy_effect_selection_scroll,fairy_overcharge_removal,fairy_restoration,fairy_reset,fairy_effect_lock,rune_repair_anvil,rune_solvent,premium_fortune_rune_scroll,fortune_rune_scroll,premium_rune_scroll,shell_solvent,shell_purifier,shell_protection_scroll,powerful_shell_protection_scroll,divine_shell_upgrade_scroll,shell_engraving_pen,timed_card,cuarry_bank_debit_card,cellon_eraser,partner_skill_upgrade_ticket,family_experience,raid_wins_reset,specialist_experience_fill,champion_experience_card,fairy_experience_card,steam_drone_experience_card,divine_sp_upgrade_scroll,divine_soulstone,specialist_soulstone,raid_collect_quest_item,buff_potions,marriage_separation")
            .Annotation("Npgsql:Enum:item_type", "weapon,armor,fashion,jewelery,specialist,box,shell,main,upgrade,production,map,special,potion,event,title,quest1,sell,food,snack,fish,magical,part,teacher,ammo,quest2,house,garden,minigame,terrace,miniland_theme")
            .Annotation("Npgsql:Enum:map_spot_type", "act4ship_landing_angel,act4ship_landing_demon,act4raid_gate,act4raid_return,act4guardian_angel,act4guardian_demon,act5ship_landing,moritius_ship_landing,miniland_arrival")
            .Annotation("Npgsql:Enum:map_type", "normal,time_space,miniland,raid,arena,land_of_death,act4,radikun_beach,act4raid,act4ship,act7ship")
            .Annotation("Npgsql:Enum:map_type_type", "act1,act2,act3,act4,act42,act51,act52,act61,act62,act61a,act61d,comet_plain,mine1,mine2,meadow_of_mine,sunny_plain,fernon,fernon_f,cliff,land_of_the_dead,act32,cleft_of_darkness,citadel_angel,citadel_demon,oasis,celestial_spire,act8,act9,act10,act7,land_of_life")
            .Annotation("Npgsql:Enum:mate_type", "partner,pet")
            .Annotation("Npgsql:Enum:material_type", "none,cella_powder,soul_gem,complete_soul_gem,dimensional_force,dimensiolith_shard,equipment_protection_scroll,golden_equipment_protection_scroll,angels_feather,full_moon_crystal,green_soul,red_soul,blue_soul,dragon_skin,dragon_blood,dragon_heart,dragon_gem,lower_sp_protection_scroll,higher_sp_protection_scroll,river_sand,small_ruby_of_completion,small_sapphire_of_completion,small_obsidian_of_completion,small_topaz_of_completion,ruby_of_completion,sapphire_of_completion,obsidian_of_completion,topaz_of_completion,seed_of_power,saver,gillion_stone,orc_soulstone,ancient_heros_soul,gleaming_ancient_heros_soul,loa_runic_powder,moritius_obsidian,occult_bone_powder,jade,fernon_magic_crystal,spirit_king_fragment,tattoo_remover,mystic_power_crystal,time_space_shard,powerful_time_space_shard,fairy_protection_scroll,fairy_converter,fairy_effect_selection_scroll,black_titanium_bar,magic_divine_crystal,beast_king_horn_fragment,belial_runestone,paimon_shadow_sliver,paimon_soul_sliver,runic_dragon_powder,dratanium,ice_dragon_energy,fire_dragon_energy,moonlight_dragon_energy,sky_dragon_energy,ancient_dragon_runestone,corrupted_celestial_spire_fragment,rune_removal_hammer,premium_fortune_rune_scroll,fortune_rune_scroll,premium_rune_scroll,simple_shell_powder,shell_powder,improved_shell_powder,legendary_shell_powder,shell_stabiliser,shell_protection_scroll,powerful_shell_protection_scroll,divine_shell_upgrade_scroll,orc_heros_jewel,ancient_magic_dragon_crystal,rich_energy_source,polished_dimensiolith,shell_engraving_pen,champion_blessing_scroll,guaranteed_champion_blessing_scroll,lower_divine_perfection_scroll,higher_divine_perfection_scroll,blessed_resistance_scroll")
            .Annotation("Npgsql:Enum:minigame_type", "quarry,sawmill,firing_range,fishpond,typewriter,memory_table")
            .Annotation("Npgsql:Enum:miniland_state", "open,private,lock")
            .Annotation("Npgsql:Enum:monster_role", "none,onyx_dragon,faction_guardian,large_rainbow_crystal,medium_rainbow_crystal,small_rainbow_crystal,glacernon_seal")
            .Annotation("Npgsql:Enum:monster_type", "unknown,partner,npc,well,portal,boss,elite,peapod,special,gem_space_time")
            .Annotation("Npgsql:Enum:noscore_pocket_type", "equipment,main,etc,miniland,specialist,costume,wear,mount,raid,first_partner_inventory,second_partner_inventory,third_partner_inventory")
            .Annotation("Npgsql:Enum:npc_service", "equipment_upgrade,equipment_rarify,accessory_option,resistance_sum,specialist_card_upgrade,protected_equipment_upgrade,protected_equipment_rarify,lower_protected_specialist_card_upgrade,higher_protected_specialist_card_upgrade,relict_examination,family_manager,specialist_card_perfection,gold_scroll_equipment_upgrade,rune_carving,tattoo_application,tattoo_upgrade,fairy_upgrade,fairy_enchantment,shell_upgrade,divine_specialist_card_perfection,blessed_resistance_sum")
            .Annotation("Npgsql:Enum:penalty_type", "muted,banned,block_exp,block_f_exp,block_rep,warning")
            .Annotation("Npgsql:Enum:player_action_type", "trade_item_given,trade_gold_given,trade_bank_gold_given,item_dropped,item_picked_up,item_destroyed,npc_shop_bought,npc_shop_sold,player_shop_bought,bazaar_listed,bazaar_bought,bazaar_claimed,parcel_claimed,command_used,gold_picked_up,upgrade_succeeded,upgrade_failed,upgrade_fixed,upgrade_saved,upgrade_destroyed,warehouse_deposited,warehouse_withdrawn")
            .Annotation("Npgsql:Enum:portal_type", "ts_normal,closed,open,miniland,ts_end,ts_end_closed,exit,exit_closed,raid,effect,blue_raid,dark_raid,time_space,shop_teleport,map_portal")
            .Annotation("Npgsql:Enum:quest_reward_type", "none,gold,gold_per_monster,experience,experience_per_monster,job_experience,consecutive_item,etc_main_item,wear_item,reputation,gold_per_kill,experience_per_kill,job_experience_per_kill,not_repeatable,class_item,hero_experience,level,level_and_job_level")
            .Annotation("Npgsql:Enum:quest_type", "none,hunt,special_collect,collect_in_raid,brings,capture_without_getting_the_monster,capture,times_space,product,number_of_kill,target_reput,ts_point,dialog1,collect_in_ts,required,wear,needed,collect,transmit_gold,go_to,collect_map_entity,use,dialog2,un_know,inspect,win_raid,flower_quest,defeat_enemies,clear_spire_floors,catch_biggest_fish,defend_city,tame_pets,train_pet")
            .Annotation("Npgsql:Enum:region_type", "en,de,fr,it,pl,es,ru,cs,tr")
            .Annotation("Npgsql:Enum:respawn_type", "default_act1,return_act1,default_act5,return_act5,default_act6,default_act62,default_oasis,act4angel,act4demon,default_act8")
            .Annotation("Npgsql:Enum:scripted_instance_type", "time_space,raid,raid_act4")
            .Annotation("Npgsql:Enum:service_price_type", "family_creation,act4ship,individual_arena_entry,family_arena_entry,arena_revival,revival,mate_revival,time_space_give_up")
            .Annotation("Npgsql:Enum:skill_kind", "attack,debuff,support,emote")
            .Annotation("Npgsql:Enum:skill_trigger", "none,hunting_falcon_attack,meditation,cast_line,reel_in")
            .Annotation("Npgsql:Enum:sp_partner_rank", "not_identified_yet,f,e,d,c,b,a,s")
            .Annotation("Npgsql:Enum:specialist_gauge_side", "first,second,balanced")
            .Annotation("Npgsql:Enum:specialist_gauge_type", "heat,gravity,fuel,sharpness,holy_energy,mineral_tokens,explosive_charge_tokens,pyrosphere_tokens,spare_battery_tokens,achilles_synchronisation,admiral_yi_synchronisation,merlin_synchronisation,thor_synchronisation")
            .Annotation("Npgsql:Enum:specialist_upgrade_material", "none,souls,dragon_parts,hero_souls_and_shards,hero_souls")
            .Annotation("Npgsql:Enum:static_bonus_type", "bazaar_medal_gold,bazaar_medal_silver,back_pack,pet_basket,pet_back_pack,inventory_ticket_upgrade,cuarry_bank_vip,medal_of_erenia,adventurers_medal,medal_of_friendship,mimis_medal,family_experience_booster,raid_inventory_upgrade")
            .Annotation("Npgsql:Enum:team_blessing_scope", "everywhere,celestial_spire")
            .Annotation("Npgsql:Enum:team_blessing_target", "everyone,character,pet,partner,nos_mates")
            .Annotation("Npgsql:Enum:teleporter_type", "teleporter,teleporter_on_map,teleporter_on_map_after_bar")
            .Annotation("Npgsql:Enum:upgrade_packet_type", "item_to_part,upgrade_item,cellon_item,rarify_item,sum_resistance,upgrade_sp_no_protection,upgrade_item_protected,rarify_item_protected,upgrade_sp_protected,upgrade_sp_protected2,upgrade_sp_chiken,upgrade_sp_pyjama,upgrade_sp_jajamaru,perfect_sp,upgrade_sp_pirate,upgrade_item_gold_scroll,create_fairy_zenas,create_fairy_erenia,create_fairy_fernon,fusion_item,apply_tattoo,upgrade_tattoo,carve_rune,carve_rune_premium_fortune,upgrade_tattoo_protected,carve_rune_fortune,carve_rune_premium,upgrade_fairy,enchant_fairy,upgrade_shell,engrave_shell,perfect_sp_divine,sum_resistance_blessed")
            .Annotation("Npgsql:Enum:warehouse_type", "warehouse,family_ware_house,pet_warehouse")
            .OldAnnotation("Npgsql:Enum:act4war_mode", "gathering,guardian,raid_open")
            .OldAnnotation("Npgsql:Enum:arena_type", "none,individual,family")
            .OldAnnotation("Npgsql:Enum:attack_type", "melee,ranged,magical")
            .OldAnnotation("Npgsql:Enum:authority_type", "user,moderator,game_master,administrator,root,closed,banned,unconfirmed")
            .OldAnnotation("Npgsql:Enum:b_card_recipient", "none,enemy,caster")
            .OldAnnotation("Npgsql:Enum:buff_type", "good,neutral,bad")
            .OldAnnotation("Npgsql:Enum:card_kind", "general,magic,toxic,disease")
            .OldAnnotation("Npgsql:Enum:card_trigger", "none,spouse_in_group,arena_revival,low_level_character,mission_ended,low_champion_level_character,blow_absorbed")
            .OldAnnotation("Npgsql:Enum:character_class_type", "adventurer,swordsman,archer,mage,martial_artist")
            .OldAnnotation("Npgsql:Enum:character_relation_type", "friend,hidden_spouse,spouse,blocked")
            .OldAnnotation("Npgsql:Enum:character_state", "active,inactive")
            .OldAnnotation("Npgsql:Enum:debuff_family", "none,bleeding,blackout,freeze")
            .OldAnnotation("Npgsql:Enum:element_type", "neutral,fire,water,light,dark")
            .OldAnnotation("Npgsql:Enum:equipment_type", "main_weapon,armor,hat,gloves,boots,secondary_weapon,necklace,ring,bracelet,mask,fairy,amulet,sp,costume_suit,costume_hat,weapon_skin,wing_skin,mini_pet")
            .OldAnnotation("Npgsql:Enum:faction_type", "neutral,angel,demon")
            .OldAnnotation("Npgsql:Enum:family_authority", "head,assistant,manager,member")
            .OldAnnotation("Npgsql:Enum:family_authority_type", "none,put,all")
            .OldAnnotation("Npgsql:Enum:family_log_type", "daily_message,raid_won,rainbow_battle,family_xp,family_level_up,level_up,item_upgraded,right_changed,authority_changed,family_managed,user_managed,ware_house_added,ware_house_removed,champion_level_up,mission_completed")
            .OldAnnotation("Npgsql:Enum:family_member_rank", "nothing,old_uncle,old_aunt,father,mother,uncle,aunt,brother,sister,spouse,brother2,sister2,old_son,old_daugter,middle_son,middle_daughter,young_son,young_daugter,old_little_son,old_little_daughter,little_son,little_daughter,middle_little_son,middle_little_daugter")
            .OldAnnotation("Npgsql:Enum:family_quest_kind", "mission,achievement")
            .OldAnnotation("Npgsql:Enum:family_upgrade_type", "attack_and_defence,food_and_snacks,teleport_cost,potions,warehouse,member_limit")
            .OldAnnotation("Npgsql:Enum:gender_type", "male,female")
            .OldAnnotation("Npgsql:Enum:hair_color_type", "dark_purple,yellow,blue,purple,orange,brown,green,dark_grey,light_blue,pink_red,light_yellow,light_pink,light_green,light_grey,sky_blue,black,dark_orange,dark_orange_variant2,dark_orange_variant3,dark_orange_variant4,dark_orange_variant5,dark_orange_variant6,light_orange,light_light_orange,light_light_light_orange,light_light_light_light_orange,super_light_orange,dark_yellow,light_light_yellow,kaki_yellow,super_light_yellow,super_light_yellow2,super_light_yellow3,little_dark_yellow,yellow_variant,yellow_variant1,yellow_variant2,yellow_variant3,yellow_variant4,yellow_variant5,yellow_variant6,yellow_variant7,yellow_variant8,yellow_variant9,green_variant,green_variant1,dark_green_variant,green_more_dark_variant,green_variant2,green_variant3,green_variant4,green_variant5,green_variant6,green_variant7,green_variant8,green_variant9,green_variant10,green_variant11,green_variant12,green_variant13,green_variant14,green_variant15,green_variant16,green_variant17,green_variant18,green_variant19,green_variant20,light_blue_variant1,light_blue_variant2,light_blue_variant3,light_blue_variant4,light_blue_variant5,light_blue_variant6,light_blue_variant7,light_blue_variant8,light_blue_variant9,light_blue_variant10,light_blue_variant11,light_blue_variant12,light_blue_variant13,dark_black,light_blue_variant14,light_blue_variant15,light_blue_variant16,light_blue_variant17,blue_variant,blue_variant_dark,blue_variant_dark_dark,blue_variant_dark_dark2,flash_blue,flash_blue_dark,flash_blue_dark2,flash_blue_dark3,flash_blue_dark4,flash_blue_dark5,flash_blue_dark6,flash_blue_dark7,flash_blue_dark8,flash_blue_dark9,white,flash_blue_dark10,flash_blue1,flash_blue2,flash_blue3,flash_blue4,flash_blue5,flash_purple,flash_light_purple,flash_light_purple2,flash_light_purple3,flash_light_purple4,flash_light_purple5,light_purple,purple_variant1,purple_variant2,purple_variant3,purple_variant4,purple_variant5,purple_variant6,purple_variant7,purple_variant8,purple_variant9,purple_variant10,purple_variant11,purple_variant12,purple_variant13,purple_variant14,purple_variant15")
            .OldAnnotation("Npgsql:Enum:hair_style_type", "hair_style_a,hair_style_b,hair_style_c,hair_style_d,no_hair,french_braid,choppy_bangs,savage_choppy_bangs,faux_hawk_undercut,savage_faux_hawk_undercut,jelly_rolls")
            .OldAnnotation("Npgsql:Enum:item_effect_type", "no_effect,teleport,dowsing_rod,apply_hair_die,refiner,apply_hair_style,pick_up_b_cards,restore_dignity,speaker,speech_bubble,apply_card,wig_dye,hair_style_dye,marriage_proposal,undefined,medal_of_honour,holder,gold,sp_charger,passive_skill_book,mate_capture,open_production,miniland_signpost,time_space_stone,dropped_sp_recharger,premium_sp_recharger,crafted_sp_recharger,friendship_wings,medal_of_erenia,adventurers_medal,self_introduction,specialist_medal,medal_of_friendship,mimis_medal,inventory_upgrade,ancelloans_blessing,erenias_blessing,guardian_angels_blessing,fairy_booster,pet_basket_upgrade,team_stone,raid_seal,simple_raid_box,apply_skin_partner,specialist_skin,legendary_raid_box,phenomenal_raid_box,legendary_hardcore_act4raid_box,phenomenal_hardcore_act4raid_box,legendary_act4raid_box,suction_funnel,cooking_station,change_faction,permanent_inventory_upgrade,permanent_partner_backpack,permanent_pet_basket,permanent_inventory_ticket_upgrade,inventory_ticket_upgrade,tattoo_pattern,raid_inventory_upgrade,change_specialist_wings,change_gender,point_initialisation,renaming_card,weapon_betting_protection_amulet,armor_betting_protection_amulet,weapon_reinforcement_amulet,armor_reinforcement_amulet,sealed_tarot_card,tarot_card,red_amulet,blue_amulet,reinforcement_amulet,heroic,random_heroic,rarity_increase_amulet,heroic_rarity_increase_amulet,heroic_protection_amulet,family_experience_booster,class_box,hidden_time_space_stone,attack_amulet,defense_amulet,item_pack,heat_resistance,play_effect,speed_booster,box_effect,vehicle,costume_scroll,sealed_vessel,gold_nos_merchant_upgrade,silver_nos_merchant_upgrade,pet_space_upgrade,pet_backpack_upgrade,cuarry_bank_vip_medal,cuarry_bank_savings_book,shell_identification,shell_option_removal,soul_revival,event_sp_upgrade_scroll,costume_fusion,event_specialist,minigame_durability_coupon,production_coupon,tarot_card_game,perfume,minigame_chest,release_scroll,arena_of_masters_ticket,sound_flower,relict,bandage,angel_base_flag,demon_base_flag,partner_skill_ticket,partner_skill_ticket_all,partner_slot_expansion,tattoo_safeguard_scroll,loa_switch_crystal,tattoo_switch_scroll,random_tattoo_switch_scroll,pet_guardian_angel,partner_guardian_angel,fairy_protection_scroll,fairy_converter,fairy_effect_selection_scroll,fairy_overcharge_removal,fairy_restoration,fairy_reset,fairy_effect_lock,rune_repair_anvil,rune_solvent,premium_fortune_rune_scroll,fortune_rune_scroll,premium_rune_scroll,shell_solvent,shell_purifier,shell_protection_scroll,powerful_shell_protection_scroll,divine_shell_upgrade_scroll,shell_engraving_pen,timed_card,cuarry_bank_debit_card,cellon_eraser,partner_skill_upgrade_ticket,family_experience,raid_wins_reset,specialist_experience_fill,champion_experience_card,fairy_experience_card,steam_drone_experience_card,divine_sp_upgrade_scroll,divine_soulstone,specialist_soulstone,raid_collect_quest_item,buff_potions,marriage_separation")
            .OldAnnotation("Npgsql:Enum:item_type", "weapon,armor,fashion,jewelery,specialist,box,shell,main,upgrade,production,map,special,potion,event,title,quest1,sell,food,snack,fish,magical,part,teacher,ammo,quest2,house,garden,minigame,terrace,miniland_theme")
            .OldAnnotation("Npgsql:Enum:map_spot_type", "act4ship_landing_angel,act4ship_landing_demon,act4raid_gate,act4raid_return,act4guardian_angel,act4guardian_demon,act5ship_landing,moritius_ship_landing,miniland_arrival")
            .OldAnnotation("Npgsql:Enum:map_type", "normal,time_space,miniland,raid,arena,land_of_death,act4,radikun_beach,act4raid,act4ship,act7ship")
            .OldAnnotation("Npgsql:Enum:map_type_type", "act1,act2,act3,act4,act42,act51,act52,act61,act62,act61a,act61d,comet_plain,mine1,mine2,meadow_of_mine,sunny_plain,fernon,fernon_f,cliff,land_of_the_dead,act32,cleft_of_darkness,citadel_angel,citadel_demon,oasis,celestial_spire,act8,act9,act10,act7,land_of_life")
            .OldAnnotation("Npgsql:Enum:mate_type", "partner,pet")
            .OldAnnotation("Npgsql:Enum:material_type", "none,cella_powder,soul_gem,complete_soul_gem,dimensional_force,dimensiolith_shard,equipment_protection_scroll,golden_equipment_protection_scroll,angels_feather,full_moon_crystal,green_soul,red_soul,blue_soul,dragon_skin,dragon_blood,dragon_heart,dragon_gem,lower_sp_protection_scroll,higher_sp_protection_scroll,river_sand,small_ruby_of_completion,small_sapphire_of_completion,small_obsidian_of_completion,small_topaz_of_completion,ruby_of_completion,sapphire_of_completion,obsidian_of_completion,topaz_of_completion,seed_of_power,saver,gillion_stone,orc_soulstone,ancient_heros_soul,gleaming_ancient_heros_soul,loa_runic_powder,moritius_obsidian,occult_bone_powder,jade,fernon_magic_crystal,spirit_king_fragment,tattoo_remover,mystic_power_crystal,time_space_shard,powerful_time_space_shard,fairy_protection_scroll,fairy_converter,fairy_effect_selection_scroll,black_titanium_bar,magic_divine_crystal,beast_king_horn_fragment,belial_runestone,paimon_shadow_sliver,paimon_soul_sliver,runic_dragon_powder,dratanium,ice_dragon_energy,fire_dragon_energy,moonlight_dragon_energy,sky_dragon_energy,ancient_dragon_runestone,corrupted_celestial_spire_fragment,rune_removal_hammer,premium_fortune_rune_scroll,fortune_rune_scroll,premium_rune_scroll,simple_shell_powder,shell_powder,improved_shell_powder,legendary_shell_powder,shell_stabiliser,shell_protection_scroll,powerful_shell_protection_scroll,divine_shell_upgrade_scroll,orc_heros_jewel,ancient_magic_dragon_crystal,rich_energy_source,polished_dimensiolith,shell_engraving_pen,champion_blessing_scroll,guaranteed_champion_blessing_scroll,lower_divine_perfection_scroll,higher_divine_perfection_scroll,blessed_resistance_scroll")
            .OldAnnotation("Npgsql:Enum:minigame_type", "quarry,sawmill,firing_range,fishpond,typewriter,memory_table")
            .OldAnnotation("Npgsql:Enum:miniland_state", "open,private,lock")
            .OldAnnotation("Npgsql:Enum:monster_role", "none,onyx_dragon,faction_guardian,large_rainbow_crystal,medium_rainbow_crystal,small_rainbow_crystal,glacernon_seal")
            .OldAnnotation("Npgsql:Enum:monster_type", "unknown,partner,npc,well,portal,boss,elite,peapod,special,gem_space_time")
            .OldAnnotation("Npgsql:Enum:noscore_pocket_type", "equipment,main,etc,miniland,specialist,costume,wear,mount,raid,first_partner_inventory,second_partner_inventory,third_partner_inventory")
            .OldAnnotation("Npgsql:Enum:npc_service", "equipment_upgrade,equipment_rarify,accessory_option,resistance_sum,specialist_card_upgrade,protected_equipment_upgrade,protected_equipment_rarify,lower_protected_specialist_card_upgrade,higher_protected_specialist_card_upgrade,relict_examination,family_manager,specialist_card_perfection,gold_scroll_equipment_upgrade,rune_carving,tattoo_application,tattoo_upgrade,fairy_upgrade,fairy_enchantment,shell_upgrade,divine_specialist_card_perfection,blessed_resistance_sum")
            .OldAnnotation("Npgsql:Enum:penalty_type", "muted,banned,block_exp,block_f_exp,block_rep,warning")
            .OldAnnotation("Npgsql:Enum:player_action_type", "trade_item_given,trade_gold_given,trade_bank_gold_given,item_dropped,item_picked_up,item_destroyed,npc_shop_bought,npc_shop_sold,player_shop_bought,bazaar_listed,bazaar_bought,bazaar_claimed,parcel_claimed,command_used,gold_picked_up,upgrade_succeeded,upgrade_failed,upgrade_fixed,upgrade_saved,upgrade_destroyed,warehouse_deposited,warehouse_withdrawn")
            .OldAnnotation("Npgsql:Enum:portal_type", "ts_normal,closed,open,miniland,ts_end,ts_end_closed,exit,exit_closed,raid,effect,blue_raid,dark_raid,time_space,shop_teleport,map_portal")
            .OldAnnotation("Npgsql:Enum:quest_reward_type", "none,gold,gold_per_monster,experience,experience_per_monster,job_experience,consecutive_item,etc_main_item,wear_item,reputation,gold_per_kill,experience_per_kill,job_experience_per_kill,not_repeatable,class_item,hero_experience,level,level_and_job_level")
            .OldAnnotation("Npgsql:Enum:quest_type", "none,hunt,special_collect,collect_in_raid,brings,capture_without_getting_the_monster,capture,times_space,product,number_of_kill,target_reput,ts_point,dialog1,collect_in_ts,required,wear,needed,collect,transmit_gold,go_to,collect_map_entity,use,dialog2,un_know,inspect,win_raid,flower_quest,defeat_enemies,clear_spire_floors,catch_biggest_fish,defend_city,tame_pets,train_pet")
            .OldAnnotation("Npgsql:Enum:region_type", "en,de,fr,it,pl,es,ru,cs,tr")
            .OldAnnotation("Npgsql:Enum:respawn_type", "default_act1,return_act1,default_act5,return_act5,default_act6,default_act62,default_oasis,act4angel,act4demon,default_act8")
            .OldAnnotation("Npgsql:Enum:scripted_instance_type", "time_space,raid,raid_act4")
            .OldAnnotation("Npgsql:Enum:service_price_type", "family_creation,act4ship,individual_arena_entry,family_arena_entry,arena_revival,revival,mate_revival,time_space_give_up")
            .OldAnnotation("Npgsql:Enum:skill_kind", "attack,debuff,support,emote")
            .OldAnnotation("Npgsql:Enum:skill_trigger", "none,hunting_falcon_attack,meditation,cast_line,reel_in")
            .OldAnnotation("Npgsql:Enum:sp_partner_rank", "not_identified_yet,f,e,d,c,b,a,s")
            .OldAnnotation("Npgsql:Enum:specialist_gauge_side", "first,second,balanced")
            .OldAnnotation("Npgsql:Enum:specialist_gauge_type", "heat,gravity,fuel,sharpness,holy_energy,mineral_tokens,explosive_charge_tokens,pyrosphere_tokens,spare_battery_tokens,achilles_synchronisation,admiral_yi_synchronisation,merlin_synchronisation,thor_synchronisation")
            .OldAnnotation("Npgsql:Enum:specialist_upgrade_material", "none,souls,dragon_parts,hero_souls_and_shards,hero_souls")
            .OldAnnotation("Npgsql:Enum:static_bonus_type", "bazaar_medal_gold,bazaar_medal_silver,back_pack,pet_basket,pet_back_pack,inventory_ticket_upgrade,cuarry_bank_vip,medal_of_erenia,adventurers_medal,medal_of_friendship,mimis_medal,family_experience_booster,raid_inventory_upgrade")
            .OldAnnotation("Npgsql:Enum:team_blessing_scope", "everywhere,celestial_spire")
            .OldAnnotation("Npgsql:Enum:team_blessing_target", "everyone,character,pet,partner,nos_mates")
            .OldAnnotation("Npgsql:Enum:teleporter_type", "teleporter,teleporter_on_map,teleporter_on_map_after_bar")
            .OldAnnotation("Npgsql:Enum:upgrade_packet_type", "item_to_part,upgrade_item,cellon_item,rarify_item,sum_resistance,upgrade_sp_no_protection,upgrade_item_protected,rarify_item_protected,upgrade_sp_protected,upgrade_sp_protected2,upgrade_sp_chiken,upgrade_sp_pyjama,upgrade_sp_jajamaru,perfect_sp,upgrade_sp_pirate,upgrade_item_gold_scroll,create_fairy_zenas,create_fairy_erenia,create_fairy_fernon,fusion_item,apply_tattoo,upgrade_tattoo,carve_rune,carve_rune_premium_fortune,upgrade_tattoo_protected,carve_rune_fortune,carve_rune_premium,upgrade_fairy,enchant_fairy,upgrade_shell,engrave_shell,perfect_sp_divine,sum_resistance_blessed")
            .OldAnnotation("Npgsql:Enum:warehouse_type", "warehouse,family_ware_house,pet_warehouse");

        migrationBuilder.AddColumn<Instant>(
            name: "JoinedAt",
            table: "FamilyCharacter",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "LastMonthExperience",
            table: "Family",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "LastMonthPvpPoints",
            table: "Family",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "MonthlyExperience",
            table: "Family",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "MonthlyPvpPoints",
            table: "Family",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<Instant>(
            name: "RankingMonthAt",
            table: "Family",
            type: "timestamp with time zone",
            nullable: false,
            defaultValue: NodaTime.Instant.FromUnixTimeTicks(0L));

        migrationBuilder.AddColumn<Instant>(
            name: "LastOnlineAt",
            table: "Character",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "MonthlyReputation",
            table: "Character",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.AddColumn<Instant>(
            name: "RankingMonthAt",
            table: "Character",
            type: "timestamp with time zone",
            nullable: false,
            defaultValue: NodaTime.Instant.FromUnixTimeTicks(0L));

        migrationBuilder.CreateTable(
            name: "CharacterRanking",
            columns: table => new
            {
                CharacterRankingId = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                BuiltAt = table.Column<Instant>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CharacterRanking", x => x.CharacterRankingId);
            });

        migrationBuilder.CreateTable(
            name: "CharacterRankingPlace",
            columns: table => new
            {
                CharacterRankingPlaceId = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                CharacterRankingId = table.Column<long>(type: "bigint", nullable: false),
                ServerId = table.Column<byte>(type: "smallint", nullable: false),
                RankingType = table.Column<byte>(type: "smallint", nullable: false),
                Place = table.Column<short>(type: "smallint", nullable: false),
                CharacterId = table.Column<long>(type: "bigint", nullable: false),
                Name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                Level = table.Column<byte>(type: "smallint", nullable: false),
                HeroLevel = table.Column<byte>(type: "smallint", nullable: false),
                Score = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CharacterRankingPlace", x => x.CharacterRankingPlaceId);
                table.ForeignKey(
                    name: "FK_CharacterRankingPlace_CharacterRanking_CharacterRankingId",
                    column: x => x.CharacterRankingId,
                    principalTable: "CharacterRanking",
                    principalColumn: "CharacterRankingId",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_CharacterRankingPlace_CharacterRankingId",
            table: "CharacterRankingPlace",
            column: "CharacterRankingId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "CharacterRankingPlace");

        migrationBuilder.DropTable(
            name: "CharacterRanking");

        migrationBuilder.DropColumn(
            name: "JoinedAt",
            table: "FamilyCharacter");

        migrationBuilder.DropColumn(
            name: "LastMonthExperience",
            table: "Family");

        migrationBuilder.DropColumn(
            name: "LastMonthPvpPoints",
            table: "Family");

        migrationBuilder.DropColumn(
            name: "MonthlyExperience",
            table: "Family");

        migrationBuilder.DropColumn(
            name: "MonthlyPvpPoints",
            table: "Family");

        migrationBuilder.DropColumn(
            name: "RankingMonthAt",
            table: "Family");

        migrationBuilder.DropColumn(
            name: "LastOnlineAt",
            table: "Character");

        migrationBuilder.DropColumn(
            name: "MonthlyReputation",
            table: "Character");

        migrationBuilder.DropColumn(
            name: "RankingMonthAt",
            table: "Character");

        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:Enum:act4war_mode", "gathering,guardian,raid_open")
            .Annotation("Npgsql:Enum:arena_type", "none,individual,family")
            .Annotation("Npgsql:Enum:attack_type", "melee,ranged,magical")
            .Annotation("Npgsql:Enum:authority_type", "user,moderator,game_master,administrator,root,closed,banned,unconfirmed")
            .Annotation("Npgsql:Enum:b_card_recipient", "none,enemy,caster")
            .Annotation("Npgsql:Enum:buff_type", "good,neutral,bad")
            .Annotation("Npgsql:Enum:card_kind", "general,magic,toxic,disease")
            .Annotation("Npgsql:Enum:card_trigger", "none,spouse_in_group,arena_revival,low_level_character,mission_ended,low_champion_level_character,blow_absorbed")
            .Annotation("Npgsql:Enum:character_class_type", "adventurer,swordsman,archer,mage,martial_artist")
            .Annotation("Npgsql:Enum:character_relation_type", "friend,hidden_spouse,spouse,blocked")
            .Annotation("Npgsql:Enum:character_state", "active,inactive")
            .Annotation("Npgsql:Enum:debuff_family", "none,bleeding,blackout,freeze")
            .Annotation("Npgsql:Enum:element_type", "neutral,fire,water,light,dark")
            .Annotation("Npgsql:Enum:equipment_type", "main_weapon,armor,hat,gloves,boots,secondary_weapon,necklace,ring,bracelet,mask,fairy,amulet,sp,costume_suit,costume_hat,weapon_skin,wing_skin,mini_pet")
            .Annotation("Npgsql:Enum:faction_type", "neutral,angel,demon")
            .Annotation("Npgsql:Enum:family_authority", "head,assistant,manager,member")
            .Annotation("Npgsql:Enum:family_authority_type", "none,put,all")
            .Annotation("Npgsql:Enum:family_log_type", "daily_message,raid_won,rainbow_battle,family_xp,family_level_up,level_up,item_upgraded,right_changed,authority_changed,family_managed,user_managed,ware_house_added,ware_house_removed,champion_level_up,mission_completed")
            .Annotation("Npgsql:Enum:family_member_rank", "nothing,old_uncle,old_aunt,father,mother,uncle,aunt,brother,sister,spouse,brother2,sister2,old_son,old_daugter,middle_son,middle_daughter,young_son,young_daugter,old_little_son,old_little_daughter,little_son,little_daughter,middle_little_son,middle_little_daugter")
            .Annotation("Npgsql:Enum:family_quest_kind", "mission,achievement")
            .Annotation("Npgsql:Enum:family_upgrade_type", "attack_and_defence,food_and_snacks,teleport_cost,potions,warehouse,member_limit")
            .Annotation("Npgsql:Enum:gender_type", "male,female")
            .Annotation("Npgsql:Enum:hair_color_type", "dark_purple,yellow,blue,purple,orange,brown,green,dark_grey,light_blue,pink_red,light_yellow,light_pink,light_green,light_grey,sky_blue,black,dark_orange,dark_orange_variant2,dark_orange_variant3,dark_orange_variant4,dark_orange_variant5,dark_orange_variant6,light_orange,light_light_orange,light_light_light_orange,light_light_light_light_orange,super_light_orange,dark_yellow,light_light_yellow,kaki_yellow,super_light_yellow,super_light_yellow2,super_light_yellow3,little_dark_yellow,yellow_variant,yellow_variant1,yellow_variant2,yellow_variant3,yellow_variant4,yellow_variant5,yellow_variant6,yellow_variant7,yellow_variant8,yellow_variant9,green_variant,green_variant1,dark_green_variant,green_more_dark_variant,green_variant2,green_variant3,green_variant4,green_variant5,green_variant6,green_variant7,green_variant8,green_variant9,green_variant10,green_variant11,green_variant12,green_variant13,green_variant14,green_variant15,green_variant16,green_variant17,green_variant18,green_variant19,green_variant20,light_blue_variant1,light_blue_variant2,light_blue_variant3,light_blue_variant4,light_blue_variant5,light_blue_variant6,light_blue_variant7,light_blue_variant8,light_blue_variant9,light_blue_variant10,light_blue_variant11,light_blue_variant12,light_blue_variant13,dark_black,light_blue_variant14,light_blue_variant15,light_blue_variant16,light_blue_variant17,blue_variant,blue_variant_dark,blue_variant_dark_dark,blue_variant_dark_dark2,flash_blue,flash_blue_dark,flash_blue_dark2,flash_blue_dark3,flash_blue_dark4,flash_blue_dark5,flash_blue_dark6,flash_blue_dark7,flash_blue_dark8,flash_blue_dark9,white,flash_blue_dark10,flash_blue1,flash_blue2,flash_blue3,flash_blue4,flash_blue5,flash_purple,flash_light_purple,flash_light_purple2,flash_light_purple3,flash_light_purple4,flash_light_purple5,light_purple,purple_variant1,purple_variant2,purple_variant3,purple_variant4,purple_variant5,purple_variant6,purple_variant7,purple_variant8,purple_variant9,purple_variant10,purple_variant11,purple_variant12,purple_variant13,purple_variant14,purple_variant15")
            .Annotation("Npgsql:Enum:hair_style_type", "hair_style_a,hair_style_b,hair_style_c,hair_style_d,no_hair,french_braid,choppy_bangs,savage_choppy_bangs,faux_hawk_undercut,savage_faux_hawk_undercut,jelly_rolls")
            .Annotation("Npgsql:Enum:item_effect_type", "no_effect,teleport,dowsing_rod,apply_hair_die,refiner,apply_hair_style,pick_up_b_cards,restore_dignity,speaker,speech_bubble,apply_card,wig_dye,hair_style_dye,marriage_proposal,undefined,medal_of_honour,holder,gold,sp_charger,passive_skill_book,mate_capture,open_production,miniland_signpost,time_space_stone,dropped_sp_recharger,premium_sp_recharger,crafted_sp_recharger,friendship_wings,medal_of_erenia,adventurers_medal,self_introduction,specialist_medal,medal_of_friendship,mimis_medal,inventory_upgrade,ancelloans_blessing,erenias_blessing,guardian_angels_blessing,fairy_booster,pet_basket_upgrade,team_stone,raid_seal,simple_raid_box,apply_skin_partner,specialist_skin,legendary_raid_box,phenomenal_raid_box,legendary_hardcore_act4raid_box,phenomenal_hardcore_act4raid_box,legendary_act4raid_box,suction_funnel,cooking_station,change_faction,permanent_inventory_upgrade,permanent_partner_backpack,permanent_pet_basket,permanent_inventory_ticket_upgrade,inventory_ticket_upgrade,tattoo_pattern,raid_inventory_upgrade,change_specialist_wings,change_gender,point_initialisation,renaming_card,weapon_betting_protection_amulet,armor_betting_protection_amulet,weapon_reinforcement_amulet,armor_reinforcement_amulet,sealed_tarot_card,tarot_card,red_amulet,blue_amulet,reinforcement_amulet,heroic,random_heroic,rarity_increase_amulet,heroic_rarity_increase_amulet,heroic_protection_amulet,family_experience_booster,class_box,hidden_time_space_stone,attack_amulet,defense_amulet,item_pack,heat_resistance,play_effect,speed_booster,box_effect,vehicle,costume_scroll,sealed_vessel,gold_nos_merchant_upgrade,silver_nos_merchant_upgrade,pet_space_upgrade,pet_backpack_upgrade,cuarry_bank_vip_medal,cuarry_bank_savings_book,shell_identification,shell_option_removal,soul_revival,event_sp_upgrade_scroll,costume_fusion,event_specialist,minigame_durability_coupon,production_coupon,tarot_card_game,perfume,minigame_chest,release_scroll,arena_of_masters_ticket,sound_flower,relict,bandage,angel_base_flag,demon_base_flag,partner_skill_ticket,partner_skill_ticket_all,partner_slot_expansion,tattoo_safeguard_scroll,loa_switch_crystal,tattoo_switch_scroll,random_tattoo_switch_scroll,pet_guardian_angel,partner_guardian_angel,fairy_protection_scroll,fairy_converter,fairy_effect_selection_scroll,fairy_overcharge_removal,fairy_restoration,fairy_reset,fairy_effect_lock,rune_repair_anvil,rune_solvent,premium_fortune_rune_scroll,fortune_rune_scroll,premium_rune_scroll,shell_solvent,shell_purifier,shell_protection_scroll,powerful_shell_protection_scroll,divine_shell_upgrade_scroll,shell_engraving_pen,timed_card,cuarry_bank_debit_card,cellon_eraser,partner_skill_upgrade_ticket,family_experience,raid_wins_reset,specialist_experience_fill,champion_experience_card,fairy_experience_card,steam_drone_experience_card,divine_sp_upgrade_scroll,divine_soulstone,specialist_soulstone,raid_collect_quest_item,buff_potions,marriage_separation")
            .Annotation("Npgsql:Enum:item_type", "weapon,armor,fashion,jewelery,specialist,box,shell,main,upgrade,production,map,special,potion,event,title,quest1,sell,food,snack,fish,magical,part,teacher,ammo,quest2,house,garden,minigame,terrace,miniland_theme")
            .Annotation("Npgsql:Enum:map_spot_type", "act4ship_landing_angel,act4ship_landing_demon,act4raid_gate,act4raid_return,act4guardian_angel,act4guardian_demon,act5ship_landing,moritius_ship_landing,miniland_arrival")
            .Annotation("Npgsql:Enum:map_type", "normal,time_space,miniland,raid,arena,land_of_death,act4,radikun_beach,act4raid,act4ship,act7ship")
            .Annotation("Npgsql:Enum:map_type_type", "act1,act2,act3,act4,act42,act51,act52,act61,act62,act61a,act61d,comet_plain,mine1,mine2,meadow_of_mine,sunny_plain,fernon,fernon_f,cliff,land_of_the_dead,act32,cleft_of_darkness,citadel_angel,citadel_demon,oasis,celestial_spire,act8,act9,act10,act7,land_of_life")
            .Annotation("Npgsql:Enum:mate_type", "partner,pet")
            .Annotation("Npgsql:Enum:material_type", "none,cella_powder,soul_gem,complete_soul_gem,dimensional_force,dimensiolith_shard,equipment_protection_scroll,golden_equipment_protection_scroll,angels_feather,full_moon_crystal,green_soul,red_soul,blue_soul,dragon_skin,dragon_blood,dragon_heart,dragon_gem,lower_sp_protection_scroll,higher_sp_protection_scroll,river_sand,small_ruby_of_completion,small_sapphire_of_completion,small_obsidian_of_completion,small_topaz_of_completion,ruby_of_completion,sapphire_of_completion,obsidian_of_completion,topaz_of_completion,seed_of_power,saver,gillion_stone,orc_soulstone,ancient_heros_soul,gleaming_ancient_heros_soul,loa_runic_powder,moritius_obsidian,occult_bone_powder,jade,fernon_magic_crystal,spirit_king_fragment,tattoo_remover,mystic_power_crystal,time_space_shard,powerful_time_space_shard,fairy_protection_scroll,fairy_converter,fairy_effect_selection_scroll,black_titanium_bar,magic_divine_crystal,beast_king_horn_fragment,belial_runestone,paimon_shadow_sliver,paimon_soul_sliver,runic_dragon_powder,dratanium,ice_dragon_energy,fire_dragon_energy,moonlight_dragon_energy,sky_dragon_energy,ancient_dragon_runestone,corrupted_celestial_spire_fragment,rune_removal_hammer,premium_fortune_rune_scroll,fortune_rune_scroll,premium_rune_scroll,simple_shell_powder,shell_powder,improved_shell_powder,legendary_shell_powder,shell_stabiliser,shell_protection_scroll,powerful_shell_protection_scroll,divine_shell_upgrade_scroll,orc_heros_jewel,ancient_magic_dragon_crystal,rich_energy_source,polished_dimensiolith,shell_engraving_pen,champion_blessing_scroll,guaranteed_champion_blessing_scroll,lower_divine_perfection_scroll,higher_divine_perfection_scroll,blessed_resistance_scroll")
            .Annotation("Npgsql:Enum:minigame_type", "quarry,sawmill,firing_range,fishpond,typewriter,memory_table")
            .Annotation("Npgsql:Enum:miniland_state", "open,private,lock")
            .Annotation("Npgsql:Enum:monster_role", "none,onyx_dragon,faction_guardian,large_rainbow_crystal,medium_rainbow_crystal,small_rainbow_crystal,glacernon_seal")
            .Annotation("Npgsql:Enum:monster_type", "unknown,partner,npc,well,portal,boss,elite,peapod,special,gem_space_time")
            .Annotation("Npgsql:Enum:noscore_pocket_type", "equipment,main,etc,miniland,specialist,costume,wear,mount,raid,first_partner_inventory,second_partner_inventory,third_partner_inventory")
            .Annotation("Npgsql:Enum:npc_service", "equipment_upgrade,equipment_rarify,accessory_option,resistance_sum,specialist_card_upgrade,protected_equipment_upgrade,protected_equipment_rarify,lower_protected_specialist_card_upgrade,higher_protected_specialist_card_upgrade,relict_examination,family_manager,specialist_card_perfection,gold_scroll_equipment_upgrade,rune_carving,tattoo_application,tattoo_upgrade,fairy_upgrade,fairy_enchantment,shell_upgrade,divine_specialist_card_perfection,blessed_resistance_sum")
            .Annotation("Npgsql:Enum:penalty_type", "muted,banned,block_exp,block_f_exp,block_rep,warning")
            .Annotation("Npgsql:Enum:player_action_type", "trade_item_given,trade_gold_given,trade_bank_gold_given,item_dropped,item_picked_up,item_destroyed,npc_shop_bought,npc_shop_sold,player_shop_bought,bazaar_listed,bazaar_bought,bazaar_claimed,parcel_claimed,command_used,gold_picked_up,upgrade_succeeded,upgrade_failed,upgrade_fixed,upgrade_saved,upgrade_destroyed,warehouse_deposited,warehouse_withdrawn")
            .Annotation("Npgsql:Enum:portal_type", "ts_normal,closed,open,miniland,ts_end,ts_end_closed,exit,exit_closed,raid,effect,blue_raid,dark_raid,time_space,shop_teleport,map_portal")
            .Annotation("Npgsql:Enum:quest_reward_type", "none,gold,gold_per_monster,experience,experience_per_monster,job_experience,consecutive_item,etc_main_item,wear_item,reputation,gold_per_kill,experience_per_kill,job_experience_per_kill,not_repeatable,class_item,hero_experience,level,level_and_job_level")
            .Annotation("Npgsql:Enum:quest_type", "none,hunt,special_collect,collect_in_raid,brings,capture_without_getting_the_monster,capture,times_space,product,number_of_kill,target_reput,ts_point,dialog1,collect_in_ts,required,wear,needed,collect,transmit_gold,go_to,collect_map_entity,use,dialog2,un_know,inspect,win_raid,flower_quest,defeat_enemies,clear_spire_floors,catch_biggest_fish,defend_city,tame_pets,train_pet")
            .Annotation("Npgsql:Enum:region_type", "en,de,fr,it,pl,es,ru,cs,tr")
            .Annotation("Npgsql:Enum:respawn_type", "default_act1,return_act1,default_act5,return_act5,default_act6,default_act62,default_oasis,act4angel,act4demon,default_act8")
            .Annotation("Npgsql:Enum:scripted_instance_type", "time_space,raid,raid_act4")
            .Annotation("Npgsql:Enum:service_price_type", "family_creation,act4ship,individual_arena_entry,family_arena_entry,arena_revival,revival,mate_revival,time_space_give_up")
            .Annotation("Npgsql:Enum:skill_kind", "attack,debuff,support,emote")
            .Annotation("Npgsql:Enum:skill_trigger", "none,hunting_falcon_attack,meditation,cast_line,reel_in")
            .Annotation("Npgsql:Enum:sp_partner_rank", "not_identified_yet,f,e,d,c,b,a,s")
            .Annotation("Npgsql:Enum:specialist_gauge_side", "first,second,balanced")
            .Annotation("Npgsql:Enum:specialist_gauge_type", "heat,gravity,fuel,sharpness,holy_energy,mineral_tokens,explosive_charge_tokens,pyrosphere_tokens,spare_battery_tokens,achilles_synchronisation,admiral_yi_synchronisation,merlin_synchronisation,thor_synchronisation")
            .Annotation("Npgsql:Enum:specialist_upgrade_material", "none,souls,dragon_parts,hero_souls_and_shards,hero_souls")
            .Annotation("Npgsql:Enum:static_bonus_type", "bazaar_medal_gold,bazaar_medal_silver,back_pack,pet_basket,pet_back_pack,inventory_ticket_upgrade,cuarry_bank_vip,medal_of_erenia,adventurers_medal,medal_of_friendship,mimis_medal,family_experience_booster,raid_inventory_upgrade")
            .Annotation("Npgsql:Enum:team_blessing_scope", "everywhere,celestial_spire")
            .Annotation("Npgsql:Enum:team_blessing_target", "everyone,character,pet,partner,nos_mates")
            .Annotation("Npgsql:Enum:teleporter_type", "teleporter,teleporter_on_map,teleporter_on_map_after_bar")
            .Annotation("Npgsql:Enum:upgrade_packet_type", "item_to_part,upgrade_item,cellon_item,rarify_item,sum_resistance,upgrade_sp_no_protection,upgrade_item_protected,rarify_item_protected,upgrade_sp_protected,upgrade_sp_protected2,upgrade_sp_chiken,upgrade_sp_pyjama,upgrade_sp_jajamaru,perfect_sp,upgrade_sp_pirate,upgrade_item_gold_scroll,create_fairy_zenas,create_fairy_erenia,create_fairy_fernon,fusion_item,apply_tattoo,upgrade_tattoo,carve_rune,carve_rune_premium_fortune,upgrade_tattoo_protected,carve_rune_fortune,carve_rune_premium,upgrade_fairy,enchant_fairy,upgrade_shell,engrave_shell,perfect_sp_divine,sum_resistance_blessed")
            .Annotation("Npgsql:Enum:warehouse_type", "warehouse,family_ware_house,pet_warehouse")
            .OldAnnotation("Npgsql:Enum:act4war_mode", "gathering,guardian,raid_open")
            .OldAnnotation("Npgsql:Enum:arena_type", "none,individual,family")
            .OldAnnotation("Npgsql:Enum:attack_type", "melee,ranged,magical")
            .OldAnnotation("Npgsql:Enum:authority_type", "user,moderator,game_master,administrator,root,closed,banned,unconfirmed")
            .OldAnnotation("Npgsql:Enum:b_card_recipient", "none,enemy,caster")
            .OldAnnotation("Npgsql:Enum:buff_type", "good,neutral,bad")
            .OldAnnotation("Npgsql:Enum:card_kind", "general,magic,toxic,disease")
            .OldAnnotation("Npgsql:Enum:card_trigger", "none,spouse_in_group,arena_revival,low_level_character,mission_ended,low_champion_level_character,blow_absorbed")
            .OldAnnotation("Npgsql:Enum:character_class_type", "adventurer,swordsman,archer,mage,martial_artist")
            .OldAnnotation("Npgsql:Enum:character_ranking_type", "popularity,reputation,combat_points")
            .OldAnnotation("Npgsql:Enum:character_relation_type", "friend,hidden_spouse,spouse,blocked")
            .OldAnnotation("Npgsql:Enum:character_state", "active,inactive")
            .OldAnnotation("Npgsql:Enum:debuff_family", "none,bleeding,blackout,freeze")
            .OldAnnotation("Npgsql:Enum:element_type", "neutral,fire,water,light,dark")
            .OldAnnotation("Npgsql:Enum:equipment_type", "main_weapon,armor,hat,gloves,boots,secondary_weapon,necklace,ring,bracelet,mask,fairy,amulet,sp,costume_suit,costume_hat,weapon_skin,wing_skin,mini_pet")
            .OldAnnotation("Npgsql:Enum:faction_type", "neutral,angel,demon")
            .OldAnnotation("Npgsql:Enum:family_authority", "head,assistant,manager,member")
            .OldAnnotation("Npgsql:Enum:family_authority_type", "none,put,all")
            .OldAnnotation("Npgsql:Enum:family_log_type", "daily_message,raid_won,rainbow_battle,family_xp,family_level_up,level_up,item_upgraded,right_changed,authority_changed,family_managed,user_managed,ware_house_added,ware_house_removed,champion_level_up,mission_completed")
            .OldAnnotation("Npgsql:Enum:family_member_rank", "nothing,old_uncle,old_aunt,father,mother,uncle,aunt,brother,sister,spouse,brother2,sister2,old_son,old_daugter,middle_son,middle_daughter,young_son,young_daugter,old_little_son,old_little_daughter,little_son,little_daughter,middle_little_son,middle_little_daugter")
            .OldAnnotation("Npgsql:Enum:family_quest_kind", "mission,achievement")
            .OldAnnotation("Npgsql:Enum:family_upgrade_type", "attack_and_defence,food_and_snacks,teleport_cost,potions,warehouse,member_limit")
            .OldAnnotation("Npgsql:Enum:gender_type", "male,female")
            .OldAnnotation("Npgsql:Enum:hair_color_type", "dark_purple,yellow,blue,purple,orange,brown,green,dark_grey,light_blue,pink_red,light_yellow,light_pink,light_green,light_grey,sky_blue,black,dark_orange,dark_orange_variant2,dark_orange_variant3,dark_orange_variant4,dark_orange_variant5,dark_orange_variant6,light_orange,light_light_orange,light_light_light_orange,light_light_light_light_orange,super_light_orange,dark_yellow,light_light_yellow,kaki_yellow,super_light_yellow,super_light_yellow2,super_light_yellow3,little_dark_yellow,yellow_variant,yellow_variant1,yellow_variant2,yellow_variant3,yellow_variant4,yellow_variant5,yellow_variant6,yellow_variant7,yellow_variant8,yellow_variant9,green_variant,green_variant1,dark_green_variant,green_more_dark_variant,green_variant2,green_variant3,green_variant4,green_variant5,green_variant6,green_variant7,green_variant8,green_variant9,green_variant10,green_variant11,green_variant12,green_variant13,green_variant14,green_variant15,green_variant16,green_variant17,green_variant18,green_variant19,green_variant20,light_blue_variant1,light_blue_variant2,light_blue_variant3,light_blue_variant4,light_blue_variant5,light_blue_variant6,light_blue_variant7,light_blue_variant8,light_blue_variant9,light_blue_variant10,light_blue_variant11,light_blue_variant12,light_blue_variant13,dark_black,light_blue_variant14,light_blue_variant15,light_blue_variant16,light_blue_variant17,blue_variant,blue_variant_dark,blue_variant_dark_dark,blue_variant_dark_dark2,flash_blue,flash_blue_dark,flash_blue_dark2,flash_blue_dark3,flash_blue_dark4,flash_blue_dark5,flash_blue_dark6,flash_blue_dark7,flash_blue_dark8,flash_blue_dark9,white,flash_blue_dark10,flash_blue1,flash_blue2,flash_blue3,flash_blue4,flash_blue5,flash_purple,flash_light_purple,flash_light_purple2,flash_light_purple3,flash_light_purple4,flash_light_purple5,light_purple,purple_variant1,purple_variant2,purple_variant3,purple_variant4,purple_variant5,purple_variant6,purple_variant7,purple_variant8,purple_variant9,purple_variant10,purple_variant11,purple_variant12,purple_variant13,purple_variant14,purple_variant15")
            .OldAnnotation("Npgsql:Enum:hair_style_type", "hair_style_a,hair_style_b,hair_style_c,hair_style_d,no_hair,french_braid,choppy_bangs,savage_choppy_bangs,faux_hawk_undercut,savage_faux_hawk_undercut,jelly_rolls")
            .OldAnnotation("Npgsql:Enum:item_effect_type", "no_effect,teleport,dowsing_rod,apply_hair_die,refiner,apply_hair_style,pick_up_b_cards,restore_dignity,speaker,speech_bubble,apply_card,wig_dye,hair_style_dye,marriage_proposal,undefined,medal_of_honour,holder,gold,sp_charger,passive_skill_book,mate_capture,open_production,miniland_signpost,time_space_stone,dropped_sp_recharger,premium_sp_recharger,crafted_sp_recharger,friendship_wings,medal_of_erenia,adventurers_medal,self_introduction,specialist_medal,medal_of_friendship,mimis_medal,inventory_upgrade,ancelloans_blessing,erenias_blessing,guardian_angels_blessing,fairy_booster,pet_basket_upgrade,team_stone,raid_seal,simple_raid_box,apply_skin_partner,specialist_skin,legendary_raid_box,phenomenal_raid_box,legendary_hardcore_act4raid_box,phenomenal_hardcore_act4raid_box,legendary_act4raid_box,suction_funnel,cooking_station,change_faction,permanent_inventory_upgrade,permanent_partner_backpack,permanent_pet_basket,permanent_inventory_ticket_upgrade,inventory_ticket_upgrade,tattoo_pattern,raid_inventory_upgrade,change_specialist_wings,change_gender,point_initialisation,renaming_card,weapon_betting_protection_amulet,armor_betting_protection_amulet,weapon_reinforcement_amulet,armor_reinforcement_amulet,sealed_tarot_card,tarot_card,red_amulet,blue_amulet,reinforcement_amulet,heroic,random_heroic,rarity_increase_amulet,heroic_rarity_increase_amulet,heroic_protection_amulet,family_experience_booster,class_box,hidden_time_space_stone,attack_amulet,defense_amulet,item_pack,heat_resistance,play_effect,speed_booster,box_effect,vehicle,costume_scroll,sealed_vessel,gold_nos_merchant_upgrade,silver_nos_merchant_upgrade,pet_space_upgrade,pet_backpack_upgrade,cuarry_bank_vip_medal,cuarry_bank_savings_book,shell_identification,shell_option_removal,soul_revival,event_sp_upgrade_scroll,costume_fusion,event_specialist,minigame_durability_coupon,production_coupon,tarot_card_game,perfume,minigame_chest,release_scroll,arena_of_masters_ticket,sound_flower,relict,bandage,angel_base_flag,demon_base_flag,partner_skill_ticket,partner_skill_ticket_all,partner_slot_expansion,tattoo_safeguard_scroll,loa_switch_crystal,tattoo_switch_scroll,random_tattoo_switch_scroll,pet_guardian_angel,partner_guardian_angel,fairy_protection_scroll,fairy_converter,fairy_effect_selection_scroll,fairy_overcharge_removal,fairy_restoration,fairy_reset,fairy_effect_lock,rune_repair_anvil,rune_solvent,premium_fortune_rune_scroll,fortune_rune_scroll,premium_rune_scroll,shell_solvent,shell_purifier,shell_protection_scroll,powerful_shell_protection_scroll,divine_shell_upgrade_scroll,shell_engraving_pen,timed_card,cuarry_bank_debit_card,cellon_eraser,partner_skill_upgrade_ticket,family_experience,raid_wins_reset,specialist_experience_fill,champion_experience_card,fairy_experience_card,steam_drone_experience_card,divine_sp_upgrade_scroll,divine_soulstone,specialist_soulstone,raid_collect_quest_item,buff_potions,marriage_separation")
            .OldAnnotation("Npgsql:Enum:item_type", "weapon,armor,fashion,jewelery,specialist,box,shell,main,upgrade,production,map,special,potion,event,title,quest1,sell,food,snack,fish,magical,part,teacher,ammo,quest2,house,garden,minigame,terrace,miniland_theme")
            .OldAnnotation("Npgsql:Enum:map_spot_type", "act4ship_landing_angel,act4ship_landing_demon,act4raid_gate,act4raid_return,act4guardian_angel,act4guardian_demon,act5ship_landing,moritius_ship_landing,miniland_arrival")
            .OldAnnotation("Npgsql:Enum:map_type", "normal,time_space,miniland,raid,arena,land_of_death,act4,radikun_beach,act4raid,act4ship,act7ship")
            .OldAnnotation("Npgsql:Enum:map_type_type", "act1,act2,act3,act4,act42,act51,act52,act61,act62,act61a,act61d,comet_plain,mine1,mine2,meadow_of_mine,sunny_plain,fernon,fernon_f,cliff,land_of_the_dead,act32,cleft_of_darkness,citadel_angel,citadel_demon,oasis,celestial_spire,act8,act9,act10,act7,land_of_life")
            .OldAnnotation("Npgsql:Enum:mate_type", "partner,pet")
            .OldAnnotation("Npgsql:Enum:material_type", "none,cella_powder,soul_gem,complete_soul_gem,dimensional_force,dimensiolith_shard,equipment_protection_scroll,golden_equipment_protection_scroll,angels_feather,full_moon_crystal,green_soul,red_soul,blue_soul,dragon_skin,dragon_blood,dragon_heart,dragon_gem,lower_sp_protection_scroll,higher_sp_protection_scroll,river_sand,small_ruby_of_completion,small_sapphire_of_completion,small_obsidian_of_completion,small_topaz_of_completion,ruby_of_completion,sapphire_of_completion,obsidian_of_completion,topaz_of_completion,seed_of_power,saver,gillion_stone,orc_soulstone,ancient_heros_soul,gleaming_ancient_heros_soul,loa_runic_powder,moritius_obsidian,occult_bone_powder,jade,fernon_magic_crystal,spirit_king_fragment,tattoo_remover,mystic_power_crystal,time_space_shard,powerful_time_space_shard,fairy_protection_scroll,fairy_converter,fairy_effect_selection_scroll,black_titanium_bar,magic_divine_crystal,beast_king_horn_fragment,belial_runestone,paimon_shadow_sliver,paimon_soul_sliver,runic_dragon_powder,dratanium,ice_dragon_energy,fire_dragon_energy,moonlight_dragon_energy,sky_dragon_energy,ancient_dragon_runestone,corrupted_celestial_spire_fragment,rune_removal_hammer,premium_fortune_rune_scroll,fortune_rune_scroll,premium_rune_scroll,simple_shell_powder,shell_powder,improved_shell_powder,legendary_shell_powder,shell_stabiliser,shell_protection_scroll,powerful_shell_protection_scroll,divine_shell_upgrade_scroll,orc_heros_jewel,ancient_magic_dragon_crystal,rich_energy_source,polished_dimensiolith,shell_engraving_pen,champion_blessing_scroll,guaranteed_champion_blessing_scroll,lower_divine_perfection_scroll,higher_divine_perfection_scroll,blessed_resistance_scroll")
            .OldAnnotation("Npgsql:Enum:minigame_type", "quarry,sawmill,firing_range,fishpond,typewriter,memory_table")
            .OldAnnotation("Npgsql:Enum:miniland_state", "open,private,lock")
            .OldAnnotation("Npgsql:Enum:monster_role", "none,onyx_dragon,faction_guardian,large_rainbow_crystal,medium_rainbow_crystal,small_rainbow_crystal,glacernon_seal")
            .OldAnnotation("Npgsql:Enum:monster_type", "unknown,partner,npc,well,portal,boss,elite,peapod,special,gem_space_time")
            .OldAnnotation("Npgsql:Enum:noscore_pocket_type", "equipment,main,etc,miniland,specialist,costume,wear,mount,raid,first_partner_inventory,second_partner_inventory,third_partner_inventory")
            .OldAnnotation("Npgsql:Enum:npc_service", "equipment_upgrade,equipment_rarify,accessory_option,resistance_sum,specialist_card_upgrade,protected_equipment_upgrade,protected_equipment_rarify,lower_protected_specialist_card_upgrade,higher_protected_specialist_card_upgrade,relict_examination,family_manager,specialist_card_perfection,gold_scroll_equipment_upgrade,rune_carving,tattoo_application,tattoo_upgrade,fairy_upgrade,fairy_enchantment,shell_upgrade,divine_specialist_card_perfection,blessed_resistance_sum")
            .OldAnnotation("Npgsql:Enum:penalty_type", "muted,banned,block_exp,block_f_exp,block_rep,warning")
            .OldAnnotation("Npgsql:Enum:player_action_type", "trade_item_given,trade_gold_given,trade_bank_gold_given,item_dropped,item_picked_up,item_destroyed,npc_shop_bought,npc_shop_sold,player_shop_bought,bazaar_listed,bazaar_bought,bazaar_claimed,parcel_claimed,command_used,gold_picked_up,upgrade_succeeded,upgrade_failed,upgrade_fixed,upgrade_saved,upgrade_destroyed,warehouse_deposited,warehouse_withdrawn")
            .OldAnnotation("Npgsql:Enum:portal_type", "ts_normal,closed,open,miniland,ts_end,ts_end_closed,exit,exit_closed,raid,effect,blue_raid,dark_raid,time_space,shop_teleport,map_portal")
            .OldAnnotation("Npgsql:Enum:quest_reward_type", "none,gold,gold_per_monster,experience,experience_per_monster,job_experience,consecutive_item,etc_main_item,wear_item,reputation,gold_per_kill,experience_per_kill,job_experience_per_kill,not_repeatable,class_item,hero_experience,level,level_and_job_level")
            .OldAnnotation("Npgsql:Enum:quest_type", "none,hunt,special_collect,collect_in_raid,brings,capture_without_getting_the_monster,capture,times_space,product,number_of_kill,target_reput,ts_point,dialog1,collect_in_ts,required,wear,needed,collect,transmit_gold,go_to,collect_map_entity,use,dialog2,un_know,inspect,win_raid,flower_quest,defeat_enemies,clear_spire_floors,catch_biggest_fish,defend_city,tame_pets,train_pet")
            .OldAnnotation("Npgsql:Enum:region_type", "en,de,fr,it,pl,es,ru,cs,tr")
            .OldAnnotation("Npgsql:Enum:respawn_type", "default_act1,return_act1,default_act5,return_act5,default_act6,default_act62,default_oasis,act4angel,act4demon,default_act8")
            .OldAnnotation("Npgsql:Enum:scripted_instance_type", "time_space,raid,raid_act4")
            .OldAnnotation("Npgsql:Enum:service_price_type", "family_creation,act4ship,individual_arena_entry,family_arena_entry,arena_revival,revival,mate_revival,time_space_give_up")
            .OldAnnotation("Npgsql:Enum:skill_kind", "attack,debuff,support,emote")
            .OldAnnotation("Npgsql:Enum:skill_trigger", "none,hunting_falcon_attack,meditation,cast_line,reel_in")
            .OldAnnotation("Npgsql:Enum:sp_partner_rank", "not_identified_yet,f,e,d,c,b,a,s")
            .OldAnnotation("Npgsql:Enum:specialist_gauge_side", "first,second,balanced")
            .OldAnnotation("Npgsql:Enum:specialist_gauge_type", "heat,gravity,fuel,sharpness,holy_energy,mineral_tokens,explosive_charge_tokens,pyrosphere_tokens,spare_battery_tokens,achilles_synchronisation,admiral_yi_synchronisation,merlin_synchronisation,thor_synchronisation")
            .OldAnnotation("Npgsql:Enum:specialist_upgrade_material", "none,souls,dragon_parts,hero_souls_and_shards,hero_souls")
            .OldAnnotation("Npgsql:Enum:static_bonus_type", "bazaar_medal_gold,bazaar_medal_silver,back_pack,pet_basket,pet_back_pack,inventory_ticket_upgrade,cuarry_bank_vip,medal_of_erenia,adventurers_medal,medal_of_friendship,mimis_medal,family_experience_booster,raid_inventory_upgrade")
            .OldAnnotation("Npgsql:Enum:team_blessing_scope", "everywhere,celestial_spire")
            .OldAnnotation("Npgsql:Enum:team_blessing_target", "everyone,character,pet,partner,nos_mates")
            .OldAnnotation("Npgsql:Enum:teleporter_type", "teleporter,teleporter_on_map,teleporter_on_map_after_bar")
            .OldAnnotation("Npgsql:Enum:upgrade_packet_type", "item_to_part,upgrade_item,cellon_item,rarify_item,sum_resistance,upgrade_sp_no_protection,upgrade_item_protected,rarify_item_protected,upgrade_sp_protected,upgrade_sp_protected2,upgrade_sp_chiken,upgrade_sp_pyjama,upgrade_sp_jajamaru,perfect_sp,upgrade_sp_pirate,upgrade_item_gold_scroll,create_fairy_zenas,create_fairy_erenia,create_fairy_fernon,fusion_item,apply_tattoo,upgrade_tattoo,carve_rune,carve_rune_premium_fortune,upgrade_tattoo_protected,carve_rune_fortune,carve_rune_premium,upgrade_fairy,enchant_fairy,upgrade_shell,engrave_shell,perfect_sp_divine,sum_resistance_blessed")
            .OldAnnotation("Npgsql:Enum:warehouse_type", "warehouse,family_ware_house,pet_warehouse");
    }
}
