using System;
using System.Collections.Generic;
using System.Linq;
using AutoEcole.Application;
using Xunit;

namespace AutoEcole.Application.Tests;

public class JunctionRulesTests
{
    private static readonly Arm[] AllArms = { Arm.North, Arm.East, Arm.South, Arm.West };

    private static RoadUser Car(string id, Arm from, Manoeuvre manoeuvre) => new(id, RoadUserKind.Car, from, manoeuvre);

    private static Junction Crossroads(params RoadUser[] users) => Crossroads(new Dictionary<Arm, ArmControl>(), users);

    private static Junction Crossroads(Dictionary<Arm, ArmControl> controls, params RoadUser[] users) => new(false, AllArms, controls, users);

    private static string Order(Junction junction) => JunctionRules.Format(JunctionRules.PassingOrder(junction));

    [Fact]
    public void Without_signs_the_car_on_the_right_goes_first()
    {
        Assert.Equal("B>A", Order(Crossroads(Car("A", Arm.South, Manoeuvre.Straight), Car("B", Arm.East, Manoeuvre.Straight))));
        Assert.Equal("A>B", Order(Crossroads(Car("A", Arm.South, Manoeuvre.Straight), Car("B", Arm.West, Manoeuvre.Straight))));
    }

    [Fact]
    public void Priority_to_the_right_chains_through_three_cars()
    {
        var junction = Crossroads(Car("A", Arm.South, Manoeuvre.Straight), Car("B", Arm.East, Manoeuvre.Straight), Car("C", Arm.North, Manoeuvre.Straight));

        Assert.Equal("C>B>A", Order(junction));
    }

    [Fact]
    public void Priority_to_the_right_holds_at_a_T_junction()
    {
        var junction = new Junction(false, new[] { Arm.North, Arm.East, Arm.South }, new Dictionary<Arm, ArmControl>(),
            new[] { Car("A", Arm.South, Manoeuvre.Straight), Car("B", Arm.East, Manoeuvre.Left) });

        Assert.Equal("B>A", Order(junction));
    }

    [Fact]
    public void A_stop_or_give_way_sign_gives_way_to_both_sides()
    {
        var stop = new Dictionary<Arm, ArmControl> { [Arm.East] = ArmControl.Stop };
        Assert.Equal("A>B", Order(Crossroads(stop, Car("A", Arm.South, Manoeuvre.Straight), Car("B", Arm.East, Manoeuvre.Straight))));

        var giveWay = new Dictionary<Arm, ArmControl> { [Arm.South] = ArmControl.GiveWay };
        Assert.Equal("B+C>A", Order(Crossroads(giveWay,
            Car("A", Arm.South, Manoeuvre.Straight), Car("B", Arm.West, Manoeuvre.Straight), Car("C", Arm.East, Manoeuvre.Straight))));
    }

    [Fact]
    public void On_the_priority_road_the_car_on_the_right_gives_way()
    {
        var controls = new Dictionary<Arm, ArmControl> { [Arm.South] = ArmControl.Priority, [Arm.East] = ArmControl.GiveWay };

        Assert.Equal("A>B", Order(Crossroads(controls, Car("A", Arm.South, Manoeuvre.Straight), Car("B", Arm.East, Manoeuvre.Straight))));
    }

    [Fact]
    public void Turning_left_lets_the_oncoming_traffic_through_even_on_green()
    {
        Assert.Equal("B>A", Order(Crossroads(Car("A", Arm.South, Manoeuvre.Left), Car("B", Arm.North, Manoeuvre.Straight))));
        Assert.Equal("A>B", Order(Crossroads(Car("A", Arm.South, Manoeuvre.Right), Car("B", Arm.North, Manoeuvre.Left))));

        var green = new Dictionary<Arm, ArmControl> { [Arm.South] = ArmControl.GreenLight, [Arm.North] = ArmControl.GreenLight };
        Assert.Equal("B>A", Order(Crossroads(green, Car("A", Arm.South, Manoeuvre.Left), Car("B", Arm.North, Manoeuvre.Straight))));
    }

    [Fact]
    public void A_red_light_waits_even_for_the_car_on_its_left()
    {
        var lights = new Dictionary<Arm, ArmControl> { [Arm.South] = ArmControl.GreenLight, [Arm.East] = ArmControl.RedLight };

        Assert.Equal("A>B", Order(Crossroads(lights, Car("A", Arm.South, Manoeuvre.Straight), Car("B", Arm.East, Manoeuvre.Straight))));
    }

    [Fact]
    public void An_emergency_vehicle_goes_first_from_anywhere_and_through_a_red_light()
    {
        var lights = new Dictionary<Arm, ArmControl> { [Arm.South] = ArmControl.GreenLight, [Arm.East] = ArmControl.RedLight };
        var ambulance = new RoadUser("B", RoadUserKind.Emergency, Arm.East, Manoeuvre.Straight);

        Assert.Equal("B>A", Order(Crossroads(lights, Car("A", Arm.South, Manoeuvre.Straight), ambulance)));
        Assert.Equal("B>A", Order(Crossroads(Car("A", Arm.South, Manoeuvre.Straight),
            new RoadUser("B", RoadUserKind.Emergency, Arm.West, Manoeuvre.Straight))));
    }

    [Fact]
    public void A_pedestrian_crossing_the_road_a_car_turns_into_goes_first_and_another_road_is_no_matter()
    {
        var walker = new RoadUser("P", RoadUserKind.Pedestrian, Arm.East, Manoeuvre.Cross);

        Assert.Equal("P>A", Order(Crossroads(Car("A", Arm.South, Manoeuvre.Right), walker)));
        Assert.Equal("A+P", Order(Crossroads(Car("A", Arm.South, Manoeuvre.Left), walker)));
    }

    [Fact]
    public void On_a_roundabout_the_ring_goes_first()
    {
        var junction = new Junction(true, AllArms, new Dictionary<Arm, ArmControl> { [Arm.South] = ArmControl.GiveWay },
            new[] { Car("A", Arm.South, Manoeuvre.Enter), Car("B", Arm.South, Manoeuvre.Ring) });

        Assert.Equal("B>A", Order(junction));
    }

    [Fact]
    public void Four_cars_without_signs_block_each_other()
    {
        var junction = Crossroads(AllArms.Select((arm, index) => Car(((char)('A' + index)).ToString(), arm, Manoeuvre.Straight)).ToArray());

        Assert.Null(JunctionRules.PassingOrder(junction));
        Assert.Equal("", Order(junction));
    }

    [Fact]
    public void Cars_whose_paths_do_not_cross_go_together()
    {
        Assert.False(JunctionRules.Crosses(Crossroads(), Car("A", Arm.South, Manoeuvre.Straight), Car("B", Arm.North, Manoeuvre.Straight)));
        Assert.False(JunctionRules.Crosses(Crossroads(), Car("A", Arm.South, Manoeuvre.Right), Car("B", Arm.West, Manoeuvre.Right)));
        Assert.True(JunctionRules.Crosses(Crossroads(), Car("A", Arm.South, Manoeuvre.Right), Car("B", Arm.West, Manoeuvre.Straight)));
        Assert.Equal("A+B", Order(Crossroads(Car("A", Arm.South, Manoeuvre.Straight), Car("B", Arm.North, Manoeuvre.Straight))));
    }

    [Fact]
    public void Any_two_cars_whose_paths_cross_have_exactly_one_that_gives_way()
    {
        var moves = new[] { Manoeuvre.Straight, Manoeuvre.Left, Manoeuvre.Right };
        var cars = AllArms.SelectMany(arm => moves.Select(move => Car(arm + "/" + move, arm, move))).ToList();
        var junction = Crossroads();

        foreach (var first in cars)
        {
            foreach (var second in cars.Where(car => car.From != first.From))
            {
                Assert.Equal(JunctionRules.Crosses(junction, first, second), JunctionRules.Crosses(junction, second, first));
                if (JunctionRules.Crosses(junction, first, second))
                {
                    Assert.True(JunctionRules.GivesWay(junction, first, second) != JunctionRules.GivesWay(junction, second, first),
                        first.Id + " / " + second.Id);
                }
            }
        }
    }

    [Fact]
    public void Every_situation_of_the_bank_follows_the_rules()
    {
        var bank = CodeBank.Load();

        Assert.True(bank.Situations.Count >= 16);
        Assert.All(bank.Situations, situation =>
        {
            Assert.NotNull(situation.Junction);
            Assert.Equal(situation.Order, Order(situation.Junction!));
        });
    }

    [Fact]
    public void Every_situation_has_one_question_and_the_first_eight_keep_their_ids()
    {
        var bank = CodeBank.Load();

        Assert.All(bank.Situations, situation =>
            Assert.Single(bank.Questions, question => question.Sign == situation.Slug && question.Theme == CodeThemes.Priorities));
        // Pupils' past answers are stored by question id.
        foreach (var id in new[] { "q.sit-right", "q.sit-stop", "q.sit-yield-left", "q.sit-three-cars", "q.sit-left-turn",
                     "q.sit-roundabout", "q.sit-emergency", "q.sit-pedestrian" })
        {
            Assert.Single(bank.Questions, question => question.Id == id);
        }
    }

    [Fact]
    public void A_situation_question_is_marked_by_the_rules_not_by_its_author()
    {
        var right = Read("B>A", ("Moi", "A>B"), ("B", "B>A"), ("Le premier arrivé", null));
        var question = right.Questions.Single(item => item.Id == "q.test");

        Assert.Equal(1, question.Correct);
        Assert.Throws<InvalidOperationException>(() => Read("A>B", ("Moi", "A>B"), ("Le premier arrivé", null)).Questions.ToList());
        Assert.Throws<InvalidOperationException>(() => Read("B>A", ("B", "B>A"), ("B aussi", "B>A")));
    }

    /// <summary>A bank with no sign and one situation (A from the south, B from the east, no sign), with the answers given.</summary>
    private static CodeBank Read(string order, params (string Text, string? Order)[] answers)
    {
        var answerJson = string.Join(",", answers.Select(answer =>
            "{\"fr\":\"" + answer.Text + "\",\"ar\":\"x\"" + (answer.Order == null ? "" : ",\"order\":\"" + answer.Order + "\"") + "}"));
        var signs = "{\"version\":\"t\",\"signs\":[],\"situations\":[{\"slug\":\"sit-test\",\"fr\":\"t\",\"ar\":\"t\",\"junction\":\"crossroads\","
            + "\"arms\":[\"north\",\"east\",\"south\",\"west\"],\"controls\":{},"
            + "\"users\":[{\"id\":\"A\",\"kind\":\"car\",\"from\":\"south\",\"move\":\"straight\"},{\"id\":\"B\",\"kind\":\"car\",\"from\":\"east\",\"move\":\"straight\"}],"
            + "\"order\":\"" + order + "\",\"question\":{\"id\":\"q.test\",\"fr\":\"?\",\"ar\":\"?\",\"answers\":[" + answerJson + "],\"whyFr\":\"\",\"whyAr\":\"\"}}]}";
        return CodeBank.Read(signs, "{\"questions\":[]}");
    }
}
